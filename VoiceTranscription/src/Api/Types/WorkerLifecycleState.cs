namespace VoiceTranscription.Api.Types;

/// <summary>
/// Describes the current lifecycle state of the external transcription worker.
/// </summary>
public enum WorkerLifecycleState {
    /// <summary>
    /// The worker is not running.
    /// </summary>
    Stopped = 0,

    /// <summary>
    /// The worker is being started.
    /// </summary>
    Starting = 1,

    /// <summary>
    /// The worker is running normally.
    /// </summary>
    Running = 2,

    /// <summary>
    /// The worker is running with a degraded configuration such as CPU fallback.
    /// </summary>
    Degraded = 3,

    /// <summary>
    /// The worker failed and transcription is unavailable.
    /// </summary>
    Failed = 4,
}
