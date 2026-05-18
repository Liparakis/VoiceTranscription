namespace VoiceTranscription.Api.Models.Transcript;

/// <summary>
/// Groups transcript text and chunk/finality metadata shared by transcript events.
/// </summary>
// ReSharper disable UnusedAutoPropertyAccessor.Global
public sealed class TranscriptTextContext {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptTextContext"/> class.
    /// </summary>
    public TranscriptTextContext(
        string text,
        string normalizedText,
        bool isFinal,
        int chunkIndex,
        int sequence
    ) {
        Text = text;
        NormalizedText = normalizedText;
        IsFinal = isFinal;
        ChunkIndex = chunkIndex;
        Sequence = sequence;
    }

    /// <summary>
    /// Gets the raw transcript text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the normalized transcript text.
    /// </summary>
    public string NormalizedText { get; }

    /// <summary>
    /// Gets a value indicating whether the text came from a final result.
    /// </summary>
    public bool IsFinal { get; }

    /// <summary>
    /// Gets the chunk index associated with the text.
    /// </summary>
    public int ChunkIndex { get; }

    /// <summary>
    /// Gets the per-session sequence number.
    /// </summary>
    public int Sequence { get; }
}
