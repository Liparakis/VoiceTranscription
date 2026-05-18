namespace VoiceTranscription.Api.Enums;

/// <summary>
/// Identifies the general kind of audio source that produced transcript text.
/// </summary>
public enum TranscriptionSourceKind {
    /// <summary>
    /// Audio captured from the local microphone.
    /// </summary>
    LocalMicrophone,

    /// <summary>
    /// Audio received from another player or remote source.
    /// </summary>
    Remote,
}
