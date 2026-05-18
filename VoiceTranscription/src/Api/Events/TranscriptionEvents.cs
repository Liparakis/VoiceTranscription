using System;
using VoiceTranscription.Api.Models.Transcript;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Api.Triggers.Identifiers;

// ReSharper disable UnusedAutoPropertyAccessor.Global
namespace VoiceTranscription.Api.Events;

/// <summary>
/// Base class for session-scoped transcription events.
/// </summary>
public abstract class TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionEvent"/> class.
    /// </summary>
    protected TranscriptSessionEvent(TranscriptEventContext context) {
        Context = context;
    }

    /// <summary>
    /// Gets the shared event context.
    /// </summary>
    public TranscriptEventContext Context { get; }

}

/// <summary>
/// Published when a session becomes active.
/// </summary>
public sealed class TranscriptSessionStartedEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionStartedEvent"/> class.
    /// </summary>
    public TranscriptSessionStartedEvent(TranscriptEventContext context, string language)
        : base(context) {
        Language = language;
    }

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
    public TranscriptPartialEvent(TranscriptEventContext context, TranscriptTextContext textContext)
        : base(context) {
        TextContext = textContext;
    }

    /// <summary>
    /// Gets the shared text context for this transcript update.
    /// </summary>
    public TranscriptTextContext TextContext { get; }

}

/// <summary>
/// Published when a final transcript is available.
/// </summary>
public sealed class TranscriptFinalEvent : TranscriptSessionEvent {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptFinalEvent"/> class.
    /// </summary>
    public TranscriptFinalEvent(
        TranscriptEventContext context,
        TranscriptTextContext textContext,
        bool isChunkFinal,
        bool isStreamFinal
    )
        : base(context) {
        TextContext = textContext;
        IsChunkFinal = isChunkFinal;
        IsStreamFinal = isStreamFinal;
    }

    /// <summary>
    /// Gets the shared text context for this transcript update.
    /// </summary>
    public TranscriptTextContext TextContext { get; }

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
    public TranscriptSessionEndedEvent(TranscriptEventContext context, string finalText, bool wasDiscarded)
        : base(context) {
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
        TranscriptEventContext context,
        TranscriptTextContext textContext,
        PhraseTriggerHandle handle,
        string triggerId,
        string matchedPhrase,
        int scorePercent
    )
        : base(context) {
        TextContext = textContext;
        Handle = handle;
        TriggerId = triggerId;
        MatchedPhrase = matchedPhrase;
        ScorePercent = scorePercent;
    }

    /// <summary>
    /// Gets the shared text context for the matched transcript.
    /// </summary>
    public TranscriptTextContext TextContext { get; }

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
    /// Gets the approximate match score as a whole-number percentage.
    /// </summary>
    public int ScorePercent { get; }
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
