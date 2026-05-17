namespace VoiceTranscription.Shared.Protocol;

/// <summary>
/// Identifies one transcription worker pipe operation.
/// </summary>
public enum WorkerRequestKind : byte
{
    /// <summary>
    /// Checks that the worker is alive and initialized.
    /// </summary>
    Ping = 0,

    /// <summary>
    /// Requests a partial transcript for one PCM payload.
    /// </summary>
    Partial = 1,

    /// <summary>
    /// Requests a final transcript for one PCM payload.
    /// </summary>
    Final = 2,
}
