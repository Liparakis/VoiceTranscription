using System;
using VoiceTranscription.Api.Triggers.Enums;

namespace VoiceTranscription.Api.Triggers;

/// <summary>
/// Describes a consumer phrase trigger.
/// </summary>
public abstract class PhraseTriggerDefinition {
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseTriggerDefinition"/> class.
    /// </summary>
    protected PhraseTriggerDefinition(
        string id,
        string[] phrases,
        PhraseMatchMode matchMode = PhraseMatchMode.Contains,
        TranscriptTextKind textKind = TranscriptTextKind.Normalized,
        int fuzzyThresholdPercent = 85,
        bool caseSensitive = false,
        bool fireOnPartial = false,
        bool fireOnFinal = true,
        PhraseSourceFilter? sourceFilter = null
    ) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Trigger id must not be empty.", nameof(id));
        }

        if (phrases == null || phrases.Length == 0) {
            throw new ArgumentException("At least one phrase is required.", nameof(phrases));
        }

        if (fuzzyThresholdPercent is < 1 or > 100) {
            throw new ArgumentOutOfRangeException(
                nameof(fuzzyThresholdPercent),
                "Fuzzy threshold percent must be between 1 and 100."
            );
        }

        Id = id;
        Phrases = phrases;
        MatchMode = matchMode;
        TextKind = textKind;
        FuzzyThresholdPercent = fuzzyThresholdPercent;
        CaseSensitive = caseSensitive;
        FireOnPartial = fireOnPartial;
        FireOnFinal = fireOnFinal;
        SourceFilter = sourceFilter ?? new PhraseSourceFilter();
    }

    /// <summary>
    /// Gets the trigger identifier supplied by the consumer.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the phrases used during matching.
    /// </summary>
    public string[] Phrases { get; }

    /// <summary>
    /// Gets the matching strategy.
    /// </summary>
    public PhraseMatchMode MatchMode { get; }

    /// <summary>
    /// Gets the transcript text representation used for matching.
    /// </summary>
    public TranscriptTextKind TextKind { get; }

    /// <summary>
    /// Gets the fuzzy threshold percent used when <see cref="MatchMode"/> is fuzzy.
    /// </summary>
    public int FuzzyThresholdPercent { get; }

    /// <summary>
    /// Gets a value indicating whether matches are case-sensitive.
    /// </summary>
    public bool CaseSensitive { get; }

    /// <summary>
    /// Gets a value indicating whether the trigger fires on partial updates.
    /// </summary>
    public bool FireOnPartial { get; }

    /// <summary>
    /// Gets a value indicating whether the trigger fires on final results.
    /// </summary>
    public bool FireOnFinal { get; }

    /// <summary>
    /// Gets the optional source filter.
    /// </summary>
    public PhraseSourceFilter SourceFilter { get; }
}
