namespace VoiceTranscription.Shared.Protocol;

/// <summary>
/// Identifies one transcription worker response status.
/// </summary>
public enum WorkerResponseStatus : byte
{
    /// <summary>
    /// The request completed successfully.
    /// </summary>
    Ok = 0,

    /// <summary>
    /// The worker is alive but cannot currently transcribe.
    /// </summary>
    Unavailable = 1,

    /// <summary>
    /// The worker failed while handling the request.
    /// </summary>
    Error = 2,
}
