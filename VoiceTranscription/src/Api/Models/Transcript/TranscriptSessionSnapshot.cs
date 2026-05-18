namespace VoiceTranscription.Api.Models.Transcript;

/// <summary>
/// Represents an immutable view of a transcript session.
/// </summary>
// ReSharper disable UnusedAutoPropertyAccessor.Global
public sealed class TranscriptSessionSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionSnapshot"/> class.
    /// </summary>
    public TranscriptSessionSnapshot(TranscriptSessionContext context, TranscriptSessionTextState textState) {
        Context = context;
        TextState = textState;
    }

    /// <summary>
    /// Gets the shared session context.
    /// </summary>
    public TranscriptSessionContext Context { get; }

    /// <summary>
    /// Gets the transcript text state.
    /// </summary>
    public TranscriptSessionTextState TextState { get; }
}
