using VoiceTranscription.Api.Types;

namespace VoiceTranscription.Api.Models;

/// <summary>
/// Describes the stable, adapter-agnostic identity of one transcript source.
/// </summary>
public sealed class TranscriptionSourceContext {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionSourceContext"/> class.
    /// </summary>
    public TranscriptionSourceContext(
        TranscriptionSourceKind kind,
        string sourceId,
        string displayLabel,
        bool isLocal,
        string? speakerId = null
    ) {
        Kind = kind;
        SourceId = string.IsNullOrWhiteSpace(sourceId) ? kind.ToString() : sourceId;
        DisplayLabel = string.IsNullOrWhiteSpace(displayLabel) ? SourceId : displayLabel;
        IsLocal = isLocal;
        SpeakerId = string.IsNullOrWhiteSpace(speakerId) ? null : speakerId;
    }

    /// <summary>
    /// Gets the coarse source kind.
    /// </summary>
    public TranscriptionSourceKind Kind { get; }

    /// <summary>
    /// Gets the stable adapter-defined source identifier.
    /// </summary>
    public string SourceId { get; }

    /// <summary>
    /// Gets a value indicating whether the source is local to this client.
    /// </summary>
    public bool IsLocal { get; }

    /// <summary>
    /// Gets the consumer-facing display label for this source.
    /// </summary>
    ///
    // ReSharper disable once UnusedAutoPropertyAccessor.Global
    public string DisplayLabel { get; }

    /// <summary>
    /// Gets the optional stable speaker identifier.
    /// </summary>
    // ReSharper disable once UnusedAutoPropertyAccessor.Global
    public string? SpeakerId { get; }
}
