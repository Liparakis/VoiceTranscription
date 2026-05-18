namespace VoiceTranscription.Api.Types;

/// <summary>
/// Identifies the source of transcribed audio.
/// </summary>
public enum TranscriptionSource {
    /// <summary>
    /// Audio captured from the local microphone.
    /// </summary>
    LocalMicrophone,

    /// <summary>
    /// Audio received on the client from another player.
    /// </summary>
    ClientReceived,

    /// <summary>
    /// Audio observed by the server before routing.
    /// </summary>
    ServerReceived
}
