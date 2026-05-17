using System;

namespace VoiceTranscription.Api;

/// <summary>
/// Describes a consumer phrase trigger.
/// </summary>
public sealed class PhraseTriggerDefinition
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PhraseTriggerDefinition"/> class.
    /// </summary>
    public PhraseTriggerDefinition(
        string id,
        string[] phrases,
        PhraseMatchMode matchMode = PhraseMatchMode.Contains,
        bool caseSensitive = false,
        bool fireOnPartial = false,
        bool fireOnFinal = true)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Trigger id must not be empty.", nameof(id));
        }

        if (phrases == null || phrases.Length == 0)
        {
            throw new ArgumentException("At least one phrase is required.", nameof(phrases));
        }

        Id = id;
        Phrases = phrases;
        MatchMode = matchMode;
        CaseSensitive = caseSensitive;
        FireOnPartial = fireOnPartial;
        FireOnFinal = fireOnFinal;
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
}
