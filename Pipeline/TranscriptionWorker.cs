using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Providers;
using VoiceTranscription.Sessions;
using VoiceTranscription.Utilities;

namespace VoiceTranscription.Pipeline;

/// <summary>
/// Processes queued voice frames on a single background worker for deterministic sessioning and provider calls.
/// </summary>
internal sealed class TranscriptionWorker : IDisposable {
    private readonly BlockingCollection<QueuedVoiceFrame> _queue;
    private readonly TranscriptionConfig _config;
    private readonly TranscriptionService _service;
    private readonly ITranscriptionProvider _provider;
    private readonly ManualLogSource _logger;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly TimeSpan _silenceFinalize;
    private readonly TimeSpan _maxUtterance;
    private readonly TimeSpan _partialInterval;
    private Task? _workerTask;
    private long _nextSessionId;
    private ActiveTranscriptSession? _activeSession;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionWorker"/> class.
    /// </summary>
    public TranscriptionWorker(
        TranscriptionConfig config,
        TranscriptionService service,
        ITranscriptionProvider provider,
        ManualLogSource logger
    ) {
        _config = config;
        _service = service;
        _provider = provider;
        _logger = logger;
        _queue = new BlockingCollection<QueuedVoiceFrame>(config.MaxQueuedFrames);
        _silenceFinalize = TimeSpan.FromMilliseconds(config.SilenceFinalizeMs);
        _maxUtterance = TimeSpan.FromMilliseconds(config.MaxUtteranceMs);
        _partialInterval = TimeSpan.FromMilliseconds(config.PartialEmitIntervalMs);
    }

    /// <summary>
    /// Starts the background worker.
    /// </summary>
    public void Start() {
        _service.SetAvailability(_config.Enabled && _provider.CanTranscribe);
        _workerTask = Task.Run(ProcessLoopAsync);
    }

    /// <summary>
    /// Attempts to enqueue one owned frame for background processing.
    /// </summary>
    public bool TryEnqueue(QueuedVoiceFrame frame) => _queue.TryAdd(frame);

    /// <inheritdoc />
    public void Dispose() {
        _queue.CompleteAdding();
        _shutdown.Cancel();

        try {
            _workerTask?.GetAwaiter().GetResult();
        } catch (Exception exception) {
            _logger.LogWarning($"The transcription worker failed during shutdown:\n{exception}");
        }

        _activeSession?.Dispose();
        _shutdown.Dispose();
        _queue.Dispose();
    }

    private async Task ProcessLoopAsync() {
        foreach (var frame in _queue.GetConsumingEnumerable()) {
            try {
                await ProcessFrameAsync(frame, _shutdown.Token).ConfigureAwait(false);
            } catch (OperationCanceledException) when (_shutdown.IsCancellationRequested) {
                break;
            } catch (Exception exception) {
                _service.PublishError("The transcription worker failed while processing a frame.", exception);
            } finally {
                frame.Dispose();
            }
        }

        if (_activeSession != null) {
            await FinalizeSessionAsync(_activeSession, DateTime.UtcNow, _shutdown.Token).ConfigureAwait(false);
            _activeSession.Dispose();
            _activeSession = null;
        }
    }

    private async Task ProcessFrameAsync(QueuedVoiceFrame frame, CancellationToken cancellationToken) {
        var session = _activeSession;
        if (session == null) {
            if (!frame.HasSpeech) {
                return;
            }

            session = CreateSession(frame.ReceivedAtUtc, frame.SampleRate, frame.Channels);
            _activeSession = session;
        }

        if (!session.TryAppend(
                frame.AsSpan(), frame.SampleRate, frame.Channels, frame.FrameDurationMs, frame.HasSpeech,
                frame.ReceivedAtUtc
            )) {
            await FinalizeSessionAsync(session, frame.ReceivedAtUtc, cancellationToken).ConfigureAwait(false);
            session.Dispose();
            _activeSession = null;
            return;
        }

        if (session.ShouldPublishStart(_config.MinSpeechFramesBeforeSession)) {
            session.PublishStart();
            var startedEvent = new TranscriptSessionStartedEvent(
                session.SessionId, frame.ReceivedAtUtc, TranscriptionSource.LocalMicrophone, session.Language
            );
            _service.PublishSessionStarted(
                startedEvent, session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
            );
        }

        if (_config.EnablePartialResults &&
            session.HasPublishedStart &&
            frame.HasSpeech &&
            session.CanAttemptPartial(frame.ReceivedAtUtc, _partialInterval)) {
            var bufferedAudioDurationMs = session.GetBufferedAudioDurationMs();
            if (bufferedAudioDurationMs >= _config.PartialMinAudioMs) {
                session.RecordPartialAttempt(frame.ReceivedAtUtc);
                var partialAudio = session.GetTrailingAudio(GetPartialWindowBytes(session));
                var partialText = await _provider.TranscribePartialAsync(
                    partialAudio, session.SampleRate, session.Channels, cancellationToken
                ).ConfigureAwait(false);
                var normalizedPartial = TextNormalizer.Normalize(partialText);
                var partialEvent = session.UpdatePartial(
                    partialText ?? string.Empty, normalizedPartial, frame.ReceivedAtUtc
                );
                if (partialEvent != null) {
                    _service.PublishPartial(
                        partialEvent, session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
                    );
                }
            }
        }

        if (session.ExceededMaxDuration(_maxUtterance) || session.HasReachedTrailingSilence(_silenceFinalize)) {
            await FinalizeSessionAsync(session, frame.ReceivedAtUtc, cancellationToken).ConfigureAwait(false);
            session.Dispose();
            _activeSession = null;
        }
    }

    private ActiveTranscriptSession CreateSession(DateTime startedAtUtc, int sampleRate, byte channels) {
        // Pre-renting the full bounded buffer avoids growth allocations during the hot session lifetime.
        var maxAudioBytes = sampleRate * channels * 2 * _config.MaxUtteranceMs / 1000;
        return new ActiveTranscriptSession(
            new TranscriptSessionId(Interlocked.Increment(ref _nextSessionId)),
            _config.Language,
            startedAtUtc,
            maxAudioBytes
        );
    }

    private int GetPartialWindowBytes(ActiveTranscriptSession session) {
        if (session.SampleRate <= 0 || session.Channels <= 0) {
            return 0;
        }

        var bytesPerSecond = session.SampleRate * session.Channels * 2;
        var desiredBytes = bytesPerSecond * _config.PartialWindowMs / 1000;
        // Align to full PCM16 sample boundaries so the worker never receives a truncated sample.
        return desiredBytes - (desiredBytes % Math.Max(2 * session.Channels, 2));
    }

    private async Task FinalizeSessionAsync(
        ActiveTranscriptSession session,
        DateTime completedAtUtc,
        CancellationToken cancellationToken
    ) {
        if (session.HasPublishedStart) {
            var finalText = await _provider.TranscribeFinalAsync(
                session.GetAudio(), session.SampleRate, session.Channels, cancellationToken
            ).ConfigureAwait(false);
            var normalizedFinal = TextNormalizer.Normalize(finalText);
            var finalEvent = session.UpdateFinal(finalText ?? string.Empty, normalizedFinal, completedAtUtc);
            if (finalEvent != null) {
                _service.PublishFinal(
                    finalEvent, session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
                );
            }

            var wasDiscarded = string.IsNullOrEmpty(normalizedFinal);
            var endedSnapshot = session.CreateSnapshot(
                isActive: false, wasDiscarded: wasDiscarded, endedAtUtc: completedAtUtc
            );
            var endedEvent = new TranscriptSessionEndedEvent(
                session.SessionId, completedAtUtc, session.FinalText, wasDiscarded
            );
            _service.PublishSessionEnded(endedEvent, endedSnapshot);
            return;
        }

        if (session.SpeechFrameCount > 0) {
            _service.PublishError(
                "A candidate transcription session was discarded before meeting the speech-frame threshold."
            );
        }
    }
}
