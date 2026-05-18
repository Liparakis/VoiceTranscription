using System;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Models.Transcript;

namespace VoiceTranscription.Api.Triggers;

/// <summary>
/// Restricts phrase routing to specific transcript sources.
/// </summary>
public sealed class PhraseSourceFilter {
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseSourceFilter"/> class.
    /// </summary>
    public PhraseSourceFilter(
        TranscriptionSourceKind[]? allowedKinds = null,
        string[]? allowedSourceIds = null,
        bool? isLocal = null
    ) {
        AllowedKinds = allowedKinds ?? [];
        AllowedSourceIds = allowedSourceIds ?? [];
        IsLocal = isLocal;
    }

    /// <summary>
    /// Gets the allowed source kinds. Empty means all kinds are allowed.
    /// </summary>
    private TranscriptionSourceKind[] AllowedKinds { get; }

    /// <summary>
    /// Gets the allowed source identifiers. Empty means all source ids are allowed.
    /// </summary>
    private string[] AllowedSourceIds { get; }

    /// <summary>
    /// Gets an optional local/remote restriction.
    /// </summary>
    private bool? IsLocal { get; }

    /// <summary>
    /// Returns a value indicating whether the provided source context matches this filter.
    /// </summary>
    public bool Matches(TranscriptionSourceContext sourceContext) {
        if (IsLocal.HasValue && sourceContext.IsLocal != IsLocal.Value) return false;
        if (AllowedKinds.Length > 0 && Array.IndexOf(AllowedKinds, sourceContext.Kind) < 0) return false;
        return AllowedSourceIds.Length <= 0 || Array.IndexOf(AllowedSourceIds, sourceContext.SourceId) >= 0;
    }
}
