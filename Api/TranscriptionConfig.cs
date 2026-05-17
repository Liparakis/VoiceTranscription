namespace VoiceTranscription.Api;

/// <summary>
/// Immutable configuration snapshot used by the engine and exposed to consumers.
/// </summary>
public sealed class TranscriptionConfig
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionConfig"/> class.
    /// </summary>
    public TranscriptionConfig(
        bool enabled,
        bool enablePartialResults,
        string language,
        string modelPath,
        string workerExecutablePath,
        int workerThreadCount,
        int workerStartupTimeoutMs,
        int silenceFinalizeMs,
        int maxUtteranceMs,
        int partialEmitIntervalMs,
        int maxHistorySessions,
        int minSpeechFramesBeforeSession,
        int maxQueuedFrames)
    {
        Enabled = enabled;
        EnablePartialResults = enablePartialResults;
        Language = language;
        ModelPath = modelPath;
        WorkerExecutablePath = workerExecutablePath;
        WorkerThreadCount = workerThreadCount;
        WorkerStartupTimeoutMs = workerStartupTimeoutMs;
        SilenceFinalizeMs = silenceFinalizeMs;
        MaxUtteranceMs = maxUtteranceMs;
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
    /// Gets the configured local model asset path.
    /// </summary>
    public string ModelPath { get; }

    /// <summary>
    /// Gets the configured worker executable path.
    /// </summary>
    public string WorkerExecutablePath { get; }

    /// <summary>
    /// Gets the maximum worker-side Whisper thread count.
    /// </summary>
    public int WorkerThreadCount { get; }

    /// <summary>
    /// Gets the worker startup timeout in milliseconds.
    /// </summary>
    public int WorkerStartupTimeoutMs { get; }

    /// <summary>
    /// Gets the silence duration required to finalize a session.
    /// </summary>
    public int SilenceFinalizeMs { get; }

    /// <summary>
    /// Gets the maximum session duration.
    /// </summary>
    public int MaxUtteranceMs { get; }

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
