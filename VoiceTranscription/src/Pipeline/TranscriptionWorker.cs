using System;
using System.Collections.Concurrent;
using System.Diagnostics;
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
    private const double PartialLatencyMultiplier = 1.25d;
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
    private int _partialAttemptCount;
    private int _partialSentCount;
    private int _partialCadenceSkipCount;
    private int _partialStaleSkipCount;
    private int _partialEmptyResultCount;
    private int _partialPublishedCount;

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
            frame.HasSpeech) {
            var partialDecisionNow = DateTime.UtcNow;
            var adaptiveInterval = GetAdaptivePartialInterval(session);
            if (!session.CanAttemptPartial(partialDecisionNow, adaptiveInterval)) {
                _partialCadenceSkipCount++;
                _logger.LogDebug(
                    $"[Scheduling] partial skipped reason=cadence session={session.SessionId} " +
                    $"cooldownMs={adaptiveInterval.TotalMilliseconds:F0} " +
                    $"attempted={_partialAttemptCount} sent={_partialSentCount} " +
                    $"cadenceSkips={_partialCadenceSkipCount} staleSkips={_partialStaleSkipCount}"
                );
            } else {
                var bufferedAudioDurationMs = session.GetBufferedAudioDurationMs();
                if (bufferedAudioDurationMs >= _config.PartialMinAudioMs) {
                    _partialAttemptCount++;
                    var partialWindowBytes = GetPartialWindowBytes(session);
                    var partialWindowDurationMs = GetAudioDurationMs(
                        partialWindowBytes, session.SampleRate, session.Channels
                    );
                    if (ShouldSkipLikelyStalePartial(session, partialWindowDurationMs)) {
                        _partialStaleSkipCount++;
                        _logger.LogDebug(
                            $"[Scheduling] partial skipped reason=stale session={session.SessionId} " +
                            $"windowMs={partialWindowDurationMs} " +
                            $"predictedLatencyMs={session.GetLastPartialLatency().TotalMilliseconds:F0} " +
                            $"attempted={_partialAttemptCount} sent={_partialSentCount} " +
                            $"cadenceSkips={_partialCadenceSkipCount} staleSkips={_partialStaleSkipCount}"
                        );
                    } else {
                        session.RecordPartialAttempt(partialDecisionNow);
                        var partialAudio = session.GetTrailingAudio(partialWindowBytes);
                        _partialSentCount++;
                        _logger.LogInfo(
                            $"[Scheduling] partial send session={session.SessionId} " +
                            $"attempt={_partialAttemptCount} sent={_partialSentCount} " +
                            $"bufferedMs={bufferedAudioDurationMs} windowMs={partialWindowDurationMs} " +
                            $"cooldownMs={adaptiveInterval.TotalMilliseconds:F0} pcmBytes={partialAudio.Length}"
                        );

                        var partialStopwatch = Stopwatch.StartNew();
                        var partialText = await _provider.TranscribePartialAsync(
                            partialAudio, session.SampleRate, session.Channels, cancellationToken
                        ).ConfigureAwait(false);
                        partialStopwatch.Stop();
                        session.RecordPartialCompletion(partialStopwatch.Elapsed);

                        var normalizedPartial = TextNormalizer.Normalize(partialText);
                        var partialEvent = session.UpdatePartial(
                            partialText ?? string.Empty, normalizedPartial, frame.ReceivedAtUtc
                        );
                        if (partialEvent != null) {
                            _partialPublishedCount++;
                            _service.PublishPartial(
                                partialEvent, session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
                            );
                            _logger.LogInfo(
                                $"[Scheduling] partial publish session={session.SessionId} " +
                                $"elapsedMs={partialStopwatch.Elapsed.TotalMilliseconds:F0} " +
                                $"textBytes={partialText?.Length ?? 0} published={_partialPublishedCount}"
                            );
                        } else {
                            _partialEmptyResultCount++;
                            _logger.LogDebug(
                                $"[Scheduling] partial noop session={session.SessionId} " +
                                $"elapsedMs={partialStopwatch.Elapsed.TotalMilliseconds:F0} " +
                                $"textBytes={partialText?.Length ?? 0} emptyOrDuplicate={_partialEmptyResultCount}"
                            );
                        }
                    }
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
        ResetPartialStats();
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

    private TimeSpan GetAdaptivePartialInterval(ActiveTranscriptSession session) {
        var adaptiveInterval = _partialInterval;
        if (!session.HasObservedPartialLatency) {
            return adaptiveInterval;
        }

        var measuredLatency = session.GetLastPartialLatency();
        var scaledLatency = TimeSpan.FromMilliseconds(Math.Ceiling(measuredLatency.TotalMilliseconds * PartialLatencyMultiplier));
        if (scaledLatency > adaptiveInterval) {
            adaptiveInterval = scaledLatency;
        }

        return adaptiveInterval;
    }

    private static int GetAudioDurationMs(int audioLengthBytes, int sampleRate, byte channels) {
        if (audioLengthBytes <= 0 || sampleRate <= 0 || channels <= 0) {
            return 0;
        }

        var bytesPerSecond = sampleRate * channels * 2;
        if (bytesPerSecond <= 0) {
            return 0;
        }

        return (int) (audioLengthBytes * 1000L / bytesPerSecond);
    }

    private static bool ShouldSkipLikelyStalePartial(ActiveTranscriptSession session, int partialWindowDurationMs) {
        if (!session.HasObservedPartialLatency || partialWindowDurationMs <= 0) {
            return false;
        }

        return session.GetLastPartialLatency() >= TimeSpan.FromMilliseconds(partialWindowDurationMs);
    }

    private void ResetPartialStats() {
        _partialAttemptCount = 0;
        _partialSentCount = 0;
        _partialCadenceSkipCount = 0;
        _partialStaleSkipCount = 0;
        _partialEmptyResultCount = 0;
        _partialPublishedCount = 0;
    }

    private async Task FinalizeSessionAsync(
        ActiveTranscriptSession session,
        DateTime completedAtUtc,
        CancellationToken cancellationToken
    ) {
        if (session.HasPublishedStart) {
            _logger.LogInfo(
                $"[Scheduling] final send session={session.SessionId} " +
                $"audioBytes={session.GetAudio().Length} sampleRate={session.SampleRate} channels={session.Channels} " +
                $"partialAttempts={_partialAttemptCount} partialSent={_partialSentCount} " +
                $"cadenceSkips={_partialCadenceSkipCount} staleSkips={_partialStaleSkipCount}"
            );
            var finalStopwatch = Stopwatch.StartNew();
            var finalText = await _provider.TranscribeFinalAsync(
                session.GetAudio(), session.SampleRate, session.Channels, cancellationToken
            ).ConfigureAwait(false);
            finalStopwatch.Stop();
            var normalizedFinal = TextNormalizer.Normalize(finalText);
            var finalEvent = session.UpdateFinal(finalText ?? string.Empty, normalizedFinal, completedAtUtc);
            if (finalEvent != null) {
                _service.PublishFinal(
                    finalEvent, session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
                );
            }

            _logger.LogInfo(
                $"[Scheduling] final complete session={session.SessionId} " +
                $"elapsedMs={finalStopwatch.Elapsed.TotalMilliseconds:F0} " +
                $"textBytes={finalText?.Length ?? 0} partialAttempts={_partialAttemptCount} " +
                $"partialSent={_partialSentCount} partialPublished={_partialPublishedCount} " +
                $"partialNoops={_partialEmptyResultCount}"
            );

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
