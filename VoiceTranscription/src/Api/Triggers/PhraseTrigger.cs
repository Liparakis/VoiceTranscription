using VoiceTranscription.Api.Triggers.Enums;

namespace VoiceTranscription.Api.Triggers;

/// <summary>
/// Concrete consumer-facing phrase trigger definition for straightforward registrations.
/// </summary>
public sealed class PhraseTrigger : PhraseTriggerDefinition {
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseTrigger"/> class.
    /// </summary>
    public PhraseTrigger(
        string id,
        string[] phrases,
        PhraseMatchMode matchMode = PhraseMatchMode.Contains,
        TranscriptTextKind textKind = TranscriptTextKind.Normalized,
        int fuzzyThresholdPercent = 85,
        bool caseSensitive = false,
        bool fireOnPartial = false,
        bool fireOnFinal = true,
        PhraseSourceFilter? sourceFilter = null
    )
        : base(
            id,
            phrases,
            matchMode,
            textKind,
            fuzzyThresholdPercent,
            caseSensitive,
            fireOnPartial,
            fireOnFinal,
            sourceFilter
        ) {
    }
}
