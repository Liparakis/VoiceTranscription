using System;
using System.Collections.Generic;

namespace VoiceTranscription.Api;

/// <summary>
/// Represents an immutable view of a transcript session.
/// </summary>
public sealed class TranscriptSessionSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionSnapshot"/> class.
    /// </summary>
    public TranscriptSessionSnapshot(
        TranscriptSessionId sessionId,
        DateTime startedAtUtc,
        DateTime? endedAtUtc,
        bool isActive,
        bool wasDiscarded,
        TranscriptionSource source,
        string language,
        string finalText,
        string latestPartialText,
        IReadOnlyList<TranscriptSegment> segments
    ) {
        SessionId = sessionId;
        StartedAtUtc = startedAtUtc;
        EndedAtUtc = endedAtUtc;
        IsActive = isActive;
        WasDiscarded = wasDiscarded;
        Source = source;
        Language = language;
        FinalText = finalText;
        LatestPartialText = latestPartialText;
        Segments = segments;
    }

    /// <summary>
    /// Gets the session identifier.
    /// </summary>
    public TranscriptSessionId SessionId { get; }

    /// <summary>
    /// Gets the UTC session start timestamp.
    /// </summary>
    public DateTime StartedAtUtc { get; }

    /// <summary>
    /// Gets the UTC session end timestamp, if the session completed.
    /// </summary>
    public DateTime? EndedAtUtc { get; }

    /// <summary>
    /// Gets a value indicating whether the session is still active.
    /// </summary>
    public bool IsActive { get; }

    /// <summary>
    /// Gets a value indicating whether the session was discarded without a usable final transcript.
    /// </summary>
    public bool WasDiscarded { get; }

    /// <summary>
    /// Gets the transcription source.
    /// </summary>
    public TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the configured language tag for the session.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets the finalized transcript text.
    /// </summary>
    public string FinalText { get; }

    /// <summary>
    /// Gets the most recent partial transcript text.
    /// </summary>
    public string LatestPartialText { get; }

    /// <summary>
    /// Gets the immutable transcript segments for the session.
    /// </summary>
    public IReadOnlyList<TranscriptSegment> Segments { get; }
}
