using System;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Identifiers;

// ReSharper disable UnusedAutoPropertyAccessor.Global
namespace VoiceTranscription.Api.Models.Transcript;

/// <summary>
/// Groups the stable identity and lifecycle metadata for one transcript session snapshot.
/// </summary>
public sealed class TranscriptSessionContext {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptSessionContext"/> class.
    /// </summary>
    public TranscriptSessionContext(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime startedAtUtc,
        DateTime? endedAtUtc,
        bool isActive,
        bool wasDiscarded,
        TranscriptionSource source,
        TranscriptionSourceContext sourceContext,
        string language
    ) {
        SessionId = sessionId;
        LogicalStreamId = logicalStreamId;
        StartedAtUtc = startedAtUtc;
        EndedAtUtc = endedAtUtc;
        IsActive = isActive;
        WasDiscarded = wasDiscarded;
        Source = source;
        SourceContext = sourceContext;
        Language = language;
    }

    /// <summary>
    /// Gets the session identifier.
    /// </summary>
    public TranscriptSessionId SessionId { get; }

    /// <summary>
    /// Gets the stable logical stream identifier.
    /// </summary>
    public LogicalStreamId LogicalStreamId { get; }

    /// <summary>
    /// Gets the UTC session start timestamp.
    /// </summary>
    public DateTime StartedAtUtc { get; }

    /// <summary>
    /// Gets the UTC session end timestamp, if any.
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
    /// Gets the coarse transcription source.
    /// </summary>
    public TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the structured source context.
    /// </summary>
    public TranscriptionSourceContext SourceContext { get; }

    /// <summary>
    /// Gets the configured language tag for the session.
    /// </summary>
    public string Language { get; }
}
