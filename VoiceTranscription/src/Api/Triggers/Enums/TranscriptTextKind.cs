namespace VoiceTranscription.Api.Triggers.Enums;

/// <summary>
/// Controls whether a trigger evaluates raw or normalized transcript text.
/// </summary>
public enum TranscriptTextKind {
    /// <summary>
    /// Match against the raw transcript text emitted by the engine.
    /// </summary>
    Raw,

    /// <summary>
    /// Match against normalized transcript text.
    /// </summary>
    Normalized,
}
