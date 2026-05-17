using System;

namespace VoiceTranscription.Api;

/// <summary>
/// Represents one transcript segment published by the engine.
/// </summary>
public sealed class TranscriptSegment
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSegment"/> class.
    /// </summary>
    public TranscriptSegment(int sequence, string text, bool isFinal, DateTime createdAtUtc)
    {
        Sequence = sequence;
        Text = text;
        IsFinal = isFinal;
        CreatedAtUtc = createdAtUtc;
    }

    /// <summary>
    /// Gets the per-session segment sequence number.
    /// </summary>
    public int Sequence { get; }

    /// <summary>
    /// Gets the segment text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether the segment is final.
    /// </summary>
    public bool IsFinal { get; }

    /// <summary>
    /// Gets the UTC creation timestamp.
    /// </summary>
    public DateTime CreatedAtUtc { get; }
}
