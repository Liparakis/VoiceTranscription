namespace VoiceTranscription.Api.Triggers.Enums;

/// <summary>
/// Controls how a phrase trigger evaluates transcript text.
/// </summary>
public enum PhraseMatchMode {
    /// <summary>
    /// Requires the normalized transcript text to match a phrase exactly.
    /// </summary>
    Exact,

    /// <summary>
    /// Requires the normalized transcript text to contain a phrase.
    /// </summary>
    Contains,

    /// <summary>
    /// Uses a regular expression phrase.
    /// </summary>
    Regex,

    /// <summary>
    /// Uses approximate string similarity against one configured phrase.
    /// </summary>
    Fuzzy
}
