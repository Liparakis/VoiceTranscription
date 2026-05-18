using System;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Identifiers;

// ReSharper disable UnusedAutoPropertyAccessor.Global
namespace VoiceTranscription.Api.Models.Transcript;

/// <summary>
/// Groups the shared identity and timing fields for one transcript event.
/// </summary>
public sealed class TranscriptEventContext {
    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptEventContext"/> class.
    /// </summary>
    public TranscriptEventContext(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        DateTime occurredAtUtc,
        TranscriptionSource source,
        TranscriptionSourceContext sourceContext
    ) {
        SessionId = sessionId;
        LogicalStreamId = logicalStreamId;
        OccurredAtUtc = occurredAtUtc;
        Source = source;
        SourceContext = sourceContext;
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
    /// Gets the UTC timestamp when the event occurred.
    /// </summary>
    public DateTime OccurredAtUtc { get; }

    /// <summary>
    /// Gets the coarse transcription source.
    /// </summary>
    public TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the structured source context.
    /// </summary>
    public TranscriptionSourceContext SourceContext { get; }
}
