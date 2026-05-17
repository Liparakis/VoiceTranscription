namespace VoiceTranscription.Api;

/// <summary>
/// Immutable configuration snapshot used by the engine and exposed to consumers.
/// </summary>
public sealed class TranscriptionConfig {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionConfig"/> class.
    /// </summary>
    public TranscriptionConfig(
        bool enabled,
        bool enablePartialResults,
        string language,
        TranscriptionModelPreset modelPreset,
        string modelPath,
        string workerExecutablePath,
        TranscriptionBackend backend,
        bool fallbackToCpu,
        bool keepDownloadedModels,
        bool deleteOldModelOnSwitch,
        bool workerAutoRestart,
        int workerThreadCount,
        int workerStartupTimeoutMs,
        int workerRequestTimeoutMs,
        int silenceFinalizeMs,
        int maxUtteranceMs,
        int partialMinAudioMs,
        int partialWindowMs,
        int partialEmitIntervalMs,
        int maxHistorySessions,
        int minSpeechFramesBeforeSession,
        int maxQueuedFrames
    ) {
        Enabled = enabled;
        EnablePartialResults = enablePartialResults;
        Language = language;
        ModelPreset = modelPreset;
        ModelPath = modelPath;
        WorkerExecutablePath = workerExecutablePath;
        Backend = backend;
        FallbackToCpu = fallbackToCpu;
        KeepDownloadedModels = keepDownloadedModels;
        DeleteOldModelOnSwitch = deleteOldModelOnSwitch;
        WorkerAutoRestart = workerAutoRestart;
        WorkerThreadCount = workerThreadCount;
        WorkerStartupTimeoutMs = workerStartupTimeoutMs;
        WorkerRequestTimeoutMs = workerRequestTimeoutMs;
        SilenceFinalizeMs = silenceFinalizeMs;
        MaxUtteranceMs = maxUtteranceMs;
        PartialMinAudioMs = partialMinAudioMs;
        PartialWindowMs = partialWindowMs;
        PartialEmitIntervalMs = partialEmitIntervalMs;
        MaxHistorySessions = maxHistorySessions;
        MinSpeechFramesBeforeSession = minSpeechFramesBeforeSession;
        MaxQueuedFrames = maxQueuedFrames;
    }

    /// <summary>
    /// Gets a value indicating whether transcription is enabled.
    /// </summary>
    public bool Enabled { get; }

    /// <summary>
    /// Gets a value indicating whether partial transcription attempts are enabled.
    /// </summary>
    public bool EnablePartialResults { get; }

    /// <summary>
    /// Gets the configured language tag.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets the configured known model preset.
    /// </summary>
    public TranscriptionModelPreset ModelPreset { get; }

    /// <summary>
    /// Gets the configured local model asset path.
    /// </summary>
    public string ModelPath { get; }

    /// <summary>
    /// Gets the configured worker executable path.
    /// </summary>
    public string WorkerExecutablePath { get; }

    /// <summary>
    /// Gets the preferred worker backend.
    /// </summary>
    public TranscriptionBackend Backend { get; }

    /// <summary>
    /// Gets a value indicating whether CPU fallback is allowed when a preferred GPU backend fails.
    /// </summary>
    public bool FallbackToCpu { get; }

    /// <summary>
    /// Gets a value indicating whether downloaded models should be retained by default.
    /// </summary>
    public bool KeepDownloadedModels { get; }

    /// <summary>
    /// Gets a value indicating whether the previous model should be deleted automatically after switching.
    /// </summary>
    public bool DeleteOldModelOnSwitch { get; }

    /// <summary>
    /// Gets a value indicating whether the worker may attempt bounded auto-restart after failure.
    /// </summary>
    public bool WorkerAutoRestart { get; }

    /// <summary>
    /// Gets the maximum worker-side Whisper thread count.
    /// </summary>
    public int WorkerThreadCount { get; }

    /// <summary>
    /// Gets the worker startup timeout in milliseconds.
    /// </summary>
    public int WorkerStartupTimeoutMs { get; }

    /// <summary>
    /// Gets the per-request worker timeout in milliseconds.
    /// </summary>
    public int WorkerRequestTimeoutMs { get; }

    /// <summary>
    /// Gets the silence duration required to finalize a session.
    /// </summary>
    public int SilenceFinalizeMs { get; }

    /// <summary>
    /// Gets the maximum session duration.
    /// </summary>
    public int MaxUtteranceMs { get; }

    /// <summary>
    /// Gets the minimum buffered audio duration required before attempting a partial.
    /// </summary>
    public int PartialMinAudioMs { get; }

    /// <summary>
    /// Gets the rolling audio window size used for partial inference.
    /// </summary>
    public int PartialWindowMs { get; }

    /// <summary>
    /// Gets the minimum time between partial updates.
    /// </summary>
    public int PartialEmitIntervalMs { get; }

    /// <summary>
    /// Gets the maximum number of completed sessions retained in memory.
    /// </summary>
    public int MaxHistorySessions { get; }

    /// <summary>
    /// Gets the minimum number of speech frames required to promote a session.
    /// </summary>
    public int MinSpeechFramesBeforeSession { get; }

    /// <summary>
    /// Gets the maximum number of queued frames before new frames are dropped.
    /// </summary>
    public int MaxQueuedFrames { get; }
}
