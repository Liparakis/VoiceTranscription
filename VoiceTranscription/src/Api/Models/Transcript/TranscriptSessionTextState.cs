using System.Collections.Generic;

// ReSharper disable UnusedAutoPropertyAccessor.Global
namespace VoiceTranscription.Api.Models.Transcript;

/// <summary>
/// Groups the transcript content state for one session snapshot.
/// </summary>
public sealed class TranscriptSessionTextState {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionTextState"/> class.
    /// </summary>
    public TranscriptSessionTextState(
        string finalText,
        string latestPartialText,
        int currentChunkIndex,
        int finalizedChunkCount,
        IReadOnlyList<TranscriptSegment> segments
    ) {
        FinalText = finalText;
        LatestPartialText = latestPartialText;
        CurrentChunkIndex = currentChunkIndex;
        FinalizedChunkCount = finalizedChunkCount;
        Segments = segments;
    }

    /// <summary>
    /// Gets the finalized transcript text.
    /// </summary>

    public string FinalText { get; }

    /// <summary>
    /// Gets the most recent partial transcript text.
    /// </summary>
    public string LatestPartialText { get; }

    /// <summary>
    /// Gets the current live chunk index.
    /// </summary>
    public int CurrentChunkIndex { get; }

    /// <summary>
    /// Gets the number of finalized chunks already emitted for this stream.
    /// </summary>
    public int FinalizedChunkCount { get; }

    /// <summary>
    /// Gets the immutable transcript segments for the session.
    /// </summary>
    public IReadOnlyList<TranscriptSegment> Segments { get; }
}
