using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Identifiers;
using VoiceTranscription.Providers.Interfaces;
using VoiceTranscription.Sessions;
using VoiceTranscription.Utilities;

namespace VoiceTranscription.Pipeline;

/// <summary>
/// Processes queued voice frames on a single background worker for deterministic sessioning and provider calls.
/// </summary>
internal sealed class TranscriptionWorker : IDisposable {
    private enum FinalizeReason {
        Silence,
        MaxUtterance,
        ManualStop,
        Unknown,
    }

    private enum UtteranceClass {
        Short,
        Interactive,
        Budgeted,
        Streaming,
    }

    private readonly struct PartialClassPolicy {
        public PartialClassPolicy(int partialMinAudioMs, int maxPartialSendsPerChunk, TimeSpan minIntervalFloor) {
            PartialMinAudioMs = partialMinAudioMs;
            MaxPartialSendsPerChunk = maxPartialSendsPerChunk;
            MinIntervalFloor = minIntervalFloor;
        }

        public int PartialMinAudioMs { get; }

        public int MaxPartialSendsPerChunk { get; }

        public TimeSpan MinIntervalFloor { get; }
    }

    private struct PartialDiagnostics {
        public int DisabledSkips;
        public int NotPublishedSkips;
        public int NoSpeechSkips;
        public int MinAudioSkips;
        public int CadenceSkips;
        public int StaleSkips;
        public int OtherSkips;
        public int PartialAttempts;
        public int PartialSent;
        public int PartialPublished;
        public int PartialNoops;
    }

    private const double PartialLatencyMultiplier = 1.25d;
    private const int ShortSpeechThresholdMs = 1000;
    private const int MediumSpeechThresholdMs = 4000;
    private const int StreamingSpeechThresholdMs = 8000;
    private const int BudgetedChunkTargetMs = 6000;
    private const int StreamingChunkTargetMs = 4000;
    private const int RolloverOverlapMs = 700;
    private const int MinShortPartialAudioMs = 500;
    private const int MediumCadencePromotionSkips = 24;
    private static readonly PartialClassPolicy ShortPolicy = new(MinShortPartialAudioMs, 1, TimeSpan.Zero);
    private static readonly PartialClassPolicy InteractivePolicy = new(0, 3, TimeSpan.FromMilliseconds(700));
    private static readonly PartialClassPolicy BudgetedPolicy = new(0, 4, TimeSpan.FromMilliseconds(900));
    private static readonly PartialClassPolicy StreamingPolicy = new(0, 2, TimeSpan.FromMilliseconds(1000));

    private readonly BlockingCollection<QueuedVoiceFrame> _queue;
    private readonly TranscriptionConfig _config;
    private readonly TranscriptionService _service;
    private readonly ITranscriptionProvider _provider;
    private readonly ManualLogSource _logger;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly TimeSpan _silenceFinalize;
    private readonly TimeSpan _maxUtterance;
    private readonly TimeSpan _partialInterval;
    private readonly List<double> _chunkFinalElapsedMs = [];
    private readonly List<int> _chunkFinalAudioBytes = [];
    private Task? _workerTask;
    private long _nextSessionId;
    private long _nextLogicalStreamId;
    private ActiveTranscriptSession? _activeSession;
    private PartialDiagnostics _partialDiagnostics;
    private UtteranceClass? _activeUtteranceClass;
    private int _currentChunkPartialSent;
    private int _rolloverChunkCount;
    private bool _enteredYapMode;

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
            await FinalizeSessionAsync(
                _activeSession,
                DateTime.UtcNow,
                _activeUtteranceClass ?? ClassifyUtterance(_activeSession),
                FinalizeReason.ManualStop,
                _shutdown.Token
            ).ConfigureAwait(false);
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

            session = CreateSession(frame, frame.ReceivedAtUtc, frame.SampleRate, frame.Channels);
            _activeSession = session;
        }

        if (!session.TryAppend(
                frame.AsSpan(),
                frame.SampleRate,
                frame.Channels,
                frame.FrameDurationMs,
                frame.HasSpeech,
                frame.ReceivedAtUtc
            )) {
            await FinalizeSessionAsync(
                    session, frame.ReceivedAtUtc, ClassifyUtterance(session), FinalizeReason.Unknown, cancellationToken
                )
                .ConfigureAwait(false);
            session.Dispose();
            _activeSession = null;
            return;
        }

        if (session.ShouldPublishStart(_config.MinSpeechFramesBeforeSession)) {
            session.PublishStart();
            var startedEvent = new TranscriptSessionStartedEvent(session.CreateEventContext(frame.ReceivedAtUtc), session.Language);
            _service.PublishSessionStarted(
                startedEvent,
                session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
            );
        }

        var utteranceClass = ClassifyUtterance(session);
        MaybeLogUtteranceClassChange(session, utteranceClass);

        await MaybeProcessPartialAsync(session, frame, utteranceClass, cancellationToken).ConfigureAwait(false);

        if (ShouldRolloverChunk(session, utteranceClass, frame.HasSpeech)) {
            await RolloverChunkAsync(session, utteranceClass, frame.ReceivedAtUtc, cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        if (utteranceClass != UtteranceClass.Streaming && session.ExceededMaxDuration(_maxUtterance)) {
            await FinalizeSessionAsync(
                    session, frame.ReceivedAtUtc, utteranceClass, FinalizeReason.MaxUtterance, cancellationToken
                )
                .ConfigureAwait(false);
            session.Dispose();
            _activeSession = null;
        } else if (session.HasReachedTrailingSilence(_silenceFinalize)) {
            await FinalizeSessionAsync(
                    session, frame.ReceivedAtUtc, utteranceClass, FinalizeReason.Silence, cancellationToken
                )
                .ConfigureAwait(false);
            session.Dispose();
            _activeSession = null;
        }
    }

    private ActiveTranscriptSession CreateSession(
        QueuedVoiceFrame frame,
        DateTime startedAtUtc,
        int sampleRate,
        byte channels
    ) {
        ResetSessionSchedulingState();
        var maxAudioBytes = sampleRate * channels * 2 * _config.MaxUtteranceMs / 1000;
        return new ActiveTranscriptSession(
            new TranscriptSessionId(Interlocked.Increment(ref _nextSessionId)),
            new LogicalStreamId(Interlocked.Increment(ref _nextLogicalStreamId)),
            frame.Source,
            frame.SourceContext,
            _config.Language,
            startedAtUtc,
            maxAudioBytes
        );
    }

    private void ResetSessionSchedulingState() {
        _partialDiagnostics = default;
        _activeUtteranceClass = null;
        _currentChunkPartialSent = 0;
        _rolloverChunkCount = 0;
        _enteredYapMode = false;
        _chunkFinalElapsedMs.Clear();
        _chunkFinalAudioBytes.Clear();
    }

    private UtteranceClass ClassifyUtterance(ActiveTranscriptSession session) {
        var speechDurationMs = session.SpeechDurationMs;
        var utteranceClass = speechDurationMs switch {
            < ShortSpeechThresholdMs => UtteranceClass.Short,
            < MediumSpeechThresholdMs => UtteranceClass.Interactive,
            < StreamingSpeechThresholdMs => UtteranceClass.Budgeted,
            _ => UtteranceClass.Streaming
        };

        if (utteranceClass == UtteranceClass.Interactive &&
            _partialDiagnostics.CadenceSkips >= MediumCadencePromotionSkips) {
            utteranceClass = UtteranceClass.Budgeted;
        }

        return utteranceClass;
    }

    private static PartialClassPolicy GetPolicyFor(UtteranceClass utteranceClass) =>
        utteranceClass switch {
            UtteranceClass.Short => ShortPolicy,
            UtteranceClass.Interactive => InteractivePolicy,
            UtteranceClass.Budgeted => BudgetedPolicy,
            UtteranceClass.Streaming => StreamingPolicy,
            _ => InteractivePolicy,
        };

    private async Task MaybeProcessPartialAsync(
        ActiveTranscriptSession session,
        QueuedVoiceFrame frame,
        UtteranceClass utteranceClass,
        CancellationToken cancellationToken
    ) {
        if (!_config.EnablePartialResults) {
            _partialDiagnostics.DisabledSkips++;
            return;
        }

        if (!session.HasPublishedStart) {
            _partialDiagnostics.NotPublishedSkips++;
            return;
        }

        if (!frame.HasSpeech) {
            _partialDiagnostics.NoSpeechSkips++;
            return;
        }

        var policy = GetPolicyFor(utteranceClass);
        if (_currentChunkPartialSent >= policy.MaxPartialSendsPerChunk) {
            _partialDiagnostics.OtherSkips++;
            return;
        }

        var partialDecisionNow = DateTime.UtcNow;
        var adaptiveInterval = GetAdaptivePartialInterval(session, policy);
        if (!session.CanAttemptPartial(partialDecisionNow, adaptiveInterval)) {
            _partialDiagnostics.CadenceSkips++;
            return;
        }

        var partialMinAudioMs = policy.PartialMinAudioMs > 0 ? policy.PartialMinAudioMs : _config.PartialMinAudioMs;
        var bufferedAudioDurationMs = session.GetBufferedAudioDurationMs();
        var freshChunkAudioDurationMs = session.GetFreshChunkAudioDurationMs();
        if (freshChunkAudioDurationMs < partialMinAudioMs) {
            _partialDiagnostics.MinAudioSkips++;
            return;
        }

        _partialDiagnostics.PartialAttempts++;
        var partialWindowBytes = GetPartialWindowBytes(session);
        if (partialWindowBytes <= 0) {
            _partialDiagnostics.OtherSkips++;
            return;
        }

        var partialWindowDurationMs = GetAudioDurationMs(partialWindowBytes, session.SampleRate, session.Channels);
        if (ShouldSkipLikelyStalePartial(session, partialWindowDurationMs)) {
            _partialDiagnostics.StaleSkips++;
            return;
        }

        session.RecordPartialAttempt(partialDecisionNow);
        var partialAudio = session.GetTrailingAudio(partialWindowBytes);
        if (partialAudio.IsEmpty) {
            _partialDiagnostics.OtherSkips++;
            return;
        }

        _currentChunkPartialSent++;
        _partialDiagnostics.PartialSent++;
        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] partial send session={session.SessionId} stream={session.LogicalStreamId} " +
                $"chunk={session.CurrentChunkIndex} class={utteranceClass} " +
                $"attempt={_partialDiagnostics.PartialAttempts} sent={_partialDiagnostics.PartialSent} " +
                $"bufferedMs={bufferedAudioDurationMs} freshBufferedMs={freshChunkAudioDurationMs} " +
                $"windowMs={partialWindowDurationMs} chunkPcmBytes={session.CurrentChunkAudioBytes} " +
                $"overlapPcmBytes={session.CurrentChunkOverlapAudioBytes} " +
                $"cooldownMs={adaptiveInterval.TotalMilliseconds:F0} pcmBytes={partialAudio.Length}"
            );
        }

        var partialStopwatch = Stopwatch.StartNew();
        var partialText = await _provider.TranscribePartialAsync(
            partialAudio,
            session.SampleRate,
            session.Channels,
            cancellationToken
        ).ConfigureAwait(false);
        partialStopwatch.Stop();
        session.RecordPartialCompletion(partialStopwatch.Elapsed);

        var normalizedPartial = TextNormalizer.Normalize(partialText);
        var partialEvent = session.UpdatePartial(partialText ?? string.Empty, normalizedPartial, frame.ReceivedAtUtc);
        if (partialEvent != null) {
            _partialDiagnostics.PartialPublished++;
            _service.PublishPartial(
                partialEvent,
                session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
            );
            //_logger.LogDebug(
            //    $"[Scheduling] partial publish session={session.SessionId} stream={session.LogicalStreamId} " +
            //    $"chunk={session.CurrentChunkIndex} elapsedMs={partialStopwatch.Elapsed.TotalMilliseconds:F0} " +
            //    $"textBytes={partialText?.Length ?? 0} published={_partialDiagnostics.PartialPublished}"
            //);
        } else {
            _partialDiagnostics.PartialNoops++;
        }
    }

    private int GetPartialWindowBytes(ActiveTranscriptSession session) {
        if (session.SampleRate <= 0 || session.Channels <= 0) {
            return 0;
        }

        var bytesPerSecond = session.SampleRate * session.Channels * 2;
        var desiredBytes = bytesPerSecond * _config.PartialWindowMs / 1000;
        return desiredBytes - (desiredBytes % Math.Max(2 * session.Channels, 2));
    }

    private TimeSpan GetAdaptivePartialInterval(ActiveTranscriptSession session, PartialClassPolicy policy) {
        var adaptiveInterval = _partialInterval;
        if (policy.MinIntervalFloor > adaptiveInterval) {
            adaptiveInterval = policy.MinIntervalFloor;
        }

        if (!session.HasObservedPartialLatency) {
            return adaptiveInterval;
        }

        var measuredLatency = session.GetLastPartialLatency();
        var scaledLatency =
            TimeSpan.FromMilliseconds(Math.Ceiling(measuredLatency.TotalMilliseconds * PartialLatencyMultiplier));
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

    private ReadOnlyMemory<byte> GetRolloverOverlapBytes(ActiveTranscriptSession session) {
        if (session.SampleRate <= 0 || session.Channels <= 0 || RolloverOverlapMs <= 0) {
            return ReadOnlyMemory<byte>.Empty;
        }

        var bytesPerSecond = session.SampleRate * session.Channels * 2;
        if (bytesPerSecond <= 0) {
            return ReadOnlyMemory<byte>.Empty;
        }

        var overlapBytes = bytesPerSecond * RolloverOverlapMs / 1000;
        overlapBytes -= overlapBytes % Math.Max(2 * session.Channels, 2);
        return overlapBytes <= 0 ? ReadOnlyMemory<byte>.Empty : session.GetTrailingAudio(overlapBytes);
    }

    private static bool ShouldSkipLikelyStalePartial(ActiveTranscriptSession session, int partialWindowDurationMs) {
        if (!session.HasObservedPartialLatency || partialWindowDurationMs <= 0) {
            return false;
        }

        return session.GetLastPartialLatency() >= TimeSpan.FromMilliseconds(partialWindowDurationMs);
    }

    private void MaybeLogUtteranceClassChange(ActiveTranscriptSession session, UtteranceClass utteranceClass) {
        if (_activeUtteranceClass == utteranceClass) {
            return;
        }

        _activeUtteranceClass = utteranceClass;
        if (utteranceClass == UtteranceClass.Streaming) {
            _enteredYapMode = true;
        }

        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] class change session={session.SessionId} stream={session.LogicalStreamId} " +
                $"chunk={session.CurrentChunkIndex} class={utteranceClass} speechMs={session.SpeechDurationMs} " +
                $"chunkSpeechMs={session.CurrentChunkSpeechDurationMs} bufferedMs={session.GetBufferedAudioDurationMs()} "
                +
                $"chunkPcmBytes={session.CurrentChunkAudioBytes} overlapPcmBytes={session.CurrentChunkOverlapAudioBytes} "
                +
                $"streamPcmBytes={session.StreamAudioBytes}"
            );
        }
    }

    private static bool ShouldRolloverChunk(
        ActiveTranscriptSession session,
        UtteranceClass utteranceClass,
        bool frameHasSpeech
    ) {
        if (!frameHasSpeech) {
            return false;
        }

        return utteranceClass switch {
            UtteranceClass.Budgeted => session.CurrentChunkSpeechDurationMs >= BudgetedChunkTargetMs,
            UtteranceClass.Streaming => session.CurrentChunkSpeechDurationMs >= StreamingChunkTargetMs,
            _ => false,
        };
    }

    private async Task RolloverChunkAsync(
        ActiveTranscriptSession session,
        UtteranceClass utteranceClass,
        DateTime completedAtUtc,
        CancellationToken cancellationToken
    ) {
        var chunkIndex = session.CurrentChunkIndex;
        var chunkDurationMs = session.GetBufferedAudioDurationMs();
        var chunkAudioBytes = session.CurrentChunkAudioBytes;
        var overlapBytes = GetRolloverOverlapBytes(session);
        var rolloverReason = utteranceClass == UtteranceClass.Streaming ? "streamingBudget" : "budgetedBudget";
        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] rollover start session={session.SessionId} stream={session.LogicalStreamId} " +
                $"chunk={chunkIndex} chunkDurationMs={chunkDurationMs} " +
                $"chunkSpeechMs={session.CurrentChunkSpeechDurationMs} " +
                $"chunkPcmBytes={chunkAudioBytes} streamPcmBytes={session.StreamAudioBytes} " +
                $"class={utteranceClass} reason={rolloverReason} overlapPcmBytes={overlapBytes.Length}"
            );
        }

        var chunkStopwatch = Stopwatch.StartNew();
        var finalText = await _provider.TranscribeFinalAsync(
            session.GetAudio(),
            session.SampleRate,
            session.Channels,
            cancellationToken
        ).ConfigureAwait(false);
        chunkStopwatch.Stop();
        _chunkFinalElapsedMs.Add(chunkStopwatch.Elapsed.TotalMilliseconds);
        _chunkFinalAudioBytes.Add(chunkAudioBytes);

        var normalizedFinal = TextNormalizer.Normalize(finalText);
        var finalEvent = session.UpdateFinal(
            finalText ?? string.Empty,
            normalizedFinal,
            completedAtUtc,
            isChunkFinal: true,
            isStreamFinal: false
        );
        if (finalEvent != null) {
            _service.PublishFinal(
                finalEvent,
                session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
            );
        }

        _rolloverChunkCount++;
        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] rollover final session={session.SessionId} stream={session.LogicalStreamId} " +
                $"chunk={chunkIndex} elapsedMs={chunkStopwatch.Elapsed.TotalMilliseconds:F0} " +
                $"chunkPcmBytes={chunkAudioBytes} " +
                $"textBytes={finalText?.Length ?? 0} class={utteranceClass} reason={rolloverReason} " +
                $"published={(finalEvent != null).ToString().ToLowerInvariant()}"
            );
        }

        session.BeginNextChunk(completedAtUtc, overlapBytes.Span);
        _currentChunkPartialSent = 0;
        _service.UpdateActiveSessionSnapshot(
            session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
        );
    }

    private async Task FinalizeSessionAsync(
        ActiveTranscriptSession session,
        DateTime completedAtUtc,
        UtteranceClass utteranceClass,
        FinalizeReason finalizeReason,
        CancellationToken cancellationToken
    ) {
        MaybeLogNoPartialDiagnostics(session, utteranceClass, finalizeReason);

        if (session.HasPublishedStart) {
            var partialSentCount = _partialDiagnostics.PartialSent;
            var partialAttemptCount = _partialDiagnostics.PartialAttempts;
            var partialPublishedCount = _partialDiagnostics.PartialPublished;
            var partialNoopCount = _partialDiagnostics.PartialNoops;
            var isChunkFinal = _enteredYapMode || session.FinalizedChunkCount > 0;

            if (_config.EnableSchedulingDiagnostics) {
                _logger.LogDebug(
                    $"[Scheduling] final send session={session.SessionId} stream={session.LogicalStreamId} " +
                    $"chunk={session.CurrentChunkIndex} class={utteranceClass} " +
                    $"audioBytes={session.GetAudio().Length} streamPcmBytes={session.StreamAudioBytes} " +
                    $"sampleRate={session.SampleRate} channels={session.Channels} " +
                    $"partialAttempts={partialAttemptCount} partialSent={partialSentCount} " +
                    $"cadenceSkips={_partialDiagnostics.CadenceSkips} staleSkips={_partialDiagnostics.StaleSkips}"
                );
            }

            var finalStopwatch = Stopwatch.StartNew();
            var finalText = await _provider.TranscribeFinalAsync(
                session.GetAudio(),
                session.SampleRate,
                session.Channels,
                cancellationToken
            ).ConfigureAwait(false);
            finalStopwatch.Stop();
            if (isChunkFinal) {
                _chunkFinalElapsedMs.Add(finalStopwatch.Elapsed.TotalMilliseconds);
                _chunkFinalAudioBytes.Add(session.CurrentChunkAudioBytes);
            }

            var normalizedFinal = TextNormalizer.Normalize(finalText);
            var finalEvent = session.UpdateFinal(
                finalText ?? string.Empty,
                normalizedFinal,
                completedAtUtc,
                isChunkFinal,
                isStreamFinal: true
            );
            if (finalEvent != null) {
                _service.PublishFinal(
                    finalEvent,
                    session.CreateSnapshot(isActive: true, wasDiscarded: false, endedAtUtc: null)
                );
            }

            if (_config.EnableSchedulingDiagnostics) {
                _logger.LogDebug(
                    $"[Scheduling] final complete session={session.SessionId} stream={session.LogicalStreamId} " +
                    $"chunk={session.CurrentChunkIndex} elapsedMs={finalStopwatch.Elapsed.TotalMilliseconds:F0} " +
                    $"chunkPcmBytes={session.CurrentChunkAudioBytes} textBytes={finalText?.Length ?? 0} " +
                    $"partialAttempts={partialAttemptCount} " +
                    $"partialSent={partialSentCount} partialPublished={partialPublishedCount} " +
                    $"partialNoops={partialNoopCount}"
                );
            }

            LogStreamSummary(session, utteranceClass);

            var wasDiscarded = string.IsNullOrWhiteSpace(session.FinalText);
            var endedSnapshot = session.CreateSnapshot(
                isActive: false, wasDiscarded: wasDiscarded, endedAtUtc: completedAtUtc
            );
            var endedEvent = new TranscriptSessionEndedEvent(
                session.CreateEventContext(completedAtUtc),
                session.FinalText,
                wasDiscarded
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

    private void MaybeLogNoPartialDiagnostics(
        ActiveTranscriptSession session,
        UtteranceClass utteranceClass,
        FinalizeReason finalizeReason
    ) {
        if (_partialDiagnostics.PartialAttempts != 0 || utteranceClass == UtteranceClass.Streaming) {
            return;
        }

        var policy = GetPolicyFor(utteranceClass);
        var partialMinAudioMs = policy.PartialMinAudioMs > 0 ? policy.PartialMinAudioMs : _config.PartialMinAudioMs;
        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] partial diagnostics: no partial attempts before finalization " +
                $"session={session.SessionId} stream={session.LogicalStreamId} class={utteranceClass} " +
                $"enablePartialResults={_config.EnablePartialResults.ToString().ToLowerInvariant()} " +
                $"hasPublishedStart={session.HasPublishedStart.ToString().ToLowerInvariant()} " +
                $"speechFrames={session.SpeechFrameCount} " +
                $"bufferedMs={session.GetBufferedAudioDurationMs()} freshBufferedMs={session.GetFreshChunkAudioDurationMs()} " +
                $"chunkPcmBytes={session.CurrentChunkAudioBytes} overlapPcmBytes={session.CurrentChunkOverlapAudioBytes} " +
                $"streamPcmBytes={session.StreamAudioBytes} " +
                $"partialMinAudioMs={partialMinAudioMs} " +
                $"partialEmitIntervalMs={_config.PartialEmitIntervalMs} " +
                $"silenceFinalizeMs={_config.SilenceFinalizeMs} " +
                $"minSpeechFramesBeforeSession={_config.MinSpeechFramesBeforeSession} " +
                $"finalizeReason={finalizeReason} " +
                $"skips={{disabled={_partialDiagnostics.DisabledSkips},notPublished={_partialDiagnostics.NotPublishedSkips},noSpeech={_partialDiagnostics.NoSpeechSkips},minAudio={_partialDiagnostics.MinAudioSkips},cadence={_partialDiagnostics.CadenceSkips},stale={_partialDiagnostics.StaleSkips},other={_partialDiagnostics.OtherSkips}}}"
            );
        }
    }

    private void LogStreamSummary(ActiveTranscriptSession session, UtteranceClass utteranceClass) {
        var latencyValues = _chunkFinalElapsedMs.Count == 0
            ? "[]"
            : "[" + string.Join(",", _chunkFinalElapsedMs.ConvertAll(value => value.ToString("F0"))) + "]";
        var chunkAudioValues = _chunkFinalAudioBytes.Count == 0
            ? "[]"
            : "[" + string.Join(",", _chunkFinalAudioBytes) + "]";
        var summaryLabel = _enteredYapMode ? "streaming summary" : "stream summary";

        if (_config.EnableSchedulingDiagnostics) {
            _logger.LogDebug(
                $"[Scheduling] {summaryLabel} session={session.SessionId} stream={session.LogicalStreamId} " +
                $"finalClass={utteranceClass} " +
                $"rolloverChunks={_rolloverChunkCount} finalizedChunks={session.FinalizedChunkCount} " +
                $"partialSent={_partialDiagnostics.PartialSent} partialPublished={_partialDiagnostics.PartialPublished} " +
                $"chunkFinalElapsedMs={latencyValues} chunkFinalPcmBytes={chunkAudioValues} " +
                $"totalSpeechMs={session.SpeechDurationMs} totalElapsedMs={session.GetStreamElapsedMs()} " +
                $"streamPcmBytes={session.StreamAudioBytes} overlapMs={RolloverOverlapMs}"
            );
        }
    }
}
