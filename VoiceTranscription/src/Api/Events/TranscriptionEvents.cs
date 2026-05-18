using System;
using VoiceTranscription.Api.Types;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Triggers;

namespace VoiceTranscription.Api.Events;

/// <summary>
/// Base class for session-scoped transcription events.
/// </summary>
public abstract class TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionEvent"/> class.
    /// </summary>
    protected TranscriptSessionEvent(TranscriptSessionId sessionId, LogicalStreamId logicalStreamId, DateTime receivedAtUtc) {
        SessionId = sessionId;
        LogicalStreamId = logicalStreamId;
        ReceivedAtUtc = receivedAtUtc;
    }

    /// <summary>
    /// Gets the session identifier.
    /// </summary>
    public TranscriptSessionId SessionId { get; }

    /// <summary>
    /// Gets the stable logical stream identifier for this event.
    /// </summary>
    public LogicalStreamId LogicalStreamId { get; }

    /// <summary>
    /// Gets the UTC event timestamp.
    /// </summary>
    public DateTime ReceivedAtUtc { get; }
}

/// <summary>
/// Published when a session becomes active.
/// </summary>
public sealed class TranscriptSessionStartedEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionStartedEvent"/> class.
    /// </summary>
    public TranscriptSessionStartedEvent(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime receivedAtUtc,
        TranscriptionSource source,
        string language
    )
        : base(sessionId, logicalStreamId, receivedAtUtc) {
        Source = source;
        Language = language;
    }

    /// <summary>
    /// Gets the audio source for the session.
    /// </summary>
    public TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the configured language tag.
    /// </summary>
    public string Language { get; }
}

/// <summary>
/// Published when a partial transcript is available.
/// </summary>
public sealed class TranscriptPartialEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptPartialEvent"/> class.
    /// </summary>
    public TranscriptPartialEvent(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime receivedAtUtc,
        string text,
        string normalizedText,
        int sequence
    )
        : base(sessionId, logicalStreamId, receivedAtUtc) {
        Text = text;
        NormalizedText = normalizedText;
        Sequence = sequence;
    }

    /// <summary>
    /// Gets the transcript text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the normalized transcript text.
    /// </summary>
    public string NormalizedText { get; }

    /// <summary>
    /// Gets the per-session sequence number.
    /// </summary>
    public int Sequence { get; }
}

/// <summary>
/// Published when a final transcript is available.
/// </summary>
public sealed class TranscriptFinalEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptFinalEvent"/> class.
    /// </summary>
    public TranscriptFinalEvent(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime receivedAtUtc,
        string text,
        string normalizedText,
        int sequence,
        int chunkIndex,
        bool isChunkFinal,
        bool isStreamFinal
    )
        : base(sessionId, logicalStreamId, receivedAtUtc) {
        Text = text;
        NormalizedText = normalizedText;
        Sequence = sequence;
        ChunkIndex = chunkIndex;
        IsChunkFinal = isChunkFinal;
        IsStreamFinal = isStreamFinal;
    }

    /// <summary>
    /// Gets the transcript text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the normalized transcript text.
    /// </summary>
    public string NormalizedText { get; }

    /// <summary>
    /// Gets the per-session sequence number.
    /// </summary>
    public int Sequence { get; }

    /// <summary>
    /// Gets the chunk index that produced this final event.
    /// </summary>
    public int ChunkIndex { get; }

    /// <summary>
    /// Gets a value indicating whether this final closed one chunk.
    /// </summary>
    public bool IsChunkFinal { get; }

    /// <summary>
    /// Gets a value indicating whether this final closed the logical stream.
    /// </summary>
    public bool IsStreamFinal { get; }
}

/// <summary>
/// Published when a session ends.
/// </summary>
public sealed class TranscriptSessionEndedEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionEndedEvent"/> class.
    /// </summary>
    public TranscriptSessionEndedEvent(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime receivedAtUtc,
        string finalText,
        bool wasDiscarded
    )
        : base(sessionId, logicalStreamId, receivedAtUtc) {
        FinalText = finalText;
        WasDiscarded = wasDiscarded;
    }

    /// <summary>
    /// Gets the final text, if any.
    /// </summary>
    public string FinalText { get; }

    /// <summary>
    /// Gets a value indicating whether the session was discarded.
    /// </summary>
    public bool WasDiscarded { get; }
}

/// <summary>
/// Published when a phrase trigger matches transcript text.
/// </summary>
public sealed class PhraseMatchedEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseMatchedEvent"/> class.
    /// </summary>
    public PhraseMatchedEvent(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime receivedAtUtc,
        PhraseTriggerHandle handle,
        string triggerId,
        string matchedPhrase,
        string text,
        bool isFinal
    )
        : base(sessionId, logicalStreamId, receivedAtUtc) {
        Handle = handle;
        TriggerId = triggerId;
        MatchedPhrase = matchedPhrase;
        Text = text;
        IsFinal = isFinal;
    }

    /// <summary>
    /// Gets the trigger handle.
    /// </summary>
    public PhraseTriggerHandle Handle { get; }

    /// <summary>
    /// Gets the consumer-defined trigger identifier.
    /// </summary>
    public string TriggerId { get; }

    /// <summary>
    /// Gets the phrase that matched.
    /// </summary>
    public string MatchedPhrase { get; }

    /// <summary>
    /// Gets the transcript text that produced the match.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether the match came from a final result.
    /// </summary>
    public bool IsFinal { get; }
}

/// <summary>
/// Published when the engine encounters an operational error.
/// </summary>
public sealed class TranscriptionErrorEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionErrorEvent"/> class.
    /// </summary>
    public TranscriptionErrorEvent(DateTime occurredAtUtc, string message, Exception? exception = null) {
        OccurredAtUtc = occurredAtUtc;
        Message = message;
        Exception = exception;
    }

    /// <summary>
    /// Gets the UTC error timestamp.
    /// </summary>
    public DateTime OccurredAtUtc { get; }

    /// <summary>
    /// Gets the error message.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Gets the associated exception, if available.
    /// </summary>
    public Exception? Exception { get; }
}

/// <summary>
/// Published when the external worker status changes.
/// </summary>
public sealed class WorkerStatusChangedEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerStatusChangedEvent"/> class.
    /// </summary>
    public WorkerStatusChangedEvent(WorkerStatusSnapshot snapshot) {
        Snapshot = snapshot;
    }

    /// <summary>
    /// Gets the new worker status snapshot.
    /// </summary>
    public WorkerStatusSnapshot Snapshot { get; }
}
