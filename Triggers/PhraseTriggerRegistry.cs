using System;
using System.Text.RegularExpressions;
using System.Threading;
using VoiceTranscription.Api;
using VoiceTranscription.Utilities;

namespace VoiceTranscription.Triggers;

/// <summary>
/// Thread-safe copy-on-write registry for phrase triggers.
/// </summary>
internal sealed class PhraseTriggerRegistry
{
    private long _nextHandleValue;
    private Entry[] _entries = Array.Empty<Entry>();

    /// <summary>
    /// Registers a phrase trigger definition.
    /// </summary>
    public PhraseTriggerHandle Register(PhraseTriggerDefinition definition)
    {
        var handle = new PhraseTriggerHandle(Interlocked.Increment(ref _nextHandleValue));
        var entry = new Entry(handle, definition);

        while (true)
        {
            var current = Volatile.Read(ref _entries);
            var updated = new Entry[current.Length + 1];
            Array.Copy(current, updated, current.Length);
            updated[current.Length] = entry;

            if (Interlocked.CompareExchange(ref _entries, updated, current) == current)
            {
                return handle;
            }
        }
    }

    /// <summary>
    /// Removes a phrase trigger if it exists.
    /// </summary>
    public void Unregister(PhraseTriggerHandle handle)
    {
        while (true)
        {
            var current = Volatile.Read(ref _entries);
            var index = Array.FindIndex(current, entry => entry.Handle == handle);
            if (index < 0)
            {
                return;
            }

            var updated = new Entry[current.Length - 1];
            if (index > 0)
            {
                Array.Copy(current, 0, updated, 0, index);
            }

            if (index < current.Length - 1)
            {
                Array.Copy(current, index + 1, updated, index, current.Length - index - 1);
            }

            if (Interlocked.CompareExchange(ref _entries, updated, current) == current)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Evaluates the current transcript text against all registered triggers.
    /// </summary>
    public PhraseMatchedEvent[] Evaluate(
        TranscriptSessionId sessionId,
        string text,
        bool isFinal,
        DateTime occurredAtUtc)
    {
        var entries = Volatile.Read(ref _entries);
        if (entries.Length == 0 || string.IsNullOrEmpty(text))
        {
            return Array.Empty<PhraseMatchedEvent>();
        }

        var matches = Array.Empty<PhraseMatchedEvent>();
        foreach (var entry in entries)
        {
            switch (isFinal)
            {
                case true when !entry.Definition.FireOnFinal:
                case false when !entry.Definition.FireOnPartial:
                    continue;
            }

            var matchedPhrase = entry.TryMatch(text);
            if (matchedPhrase == null) {
                continue;
            }

            Array.Resize(ref matches, matches.Length + 1);
            matches[^1] = new PhraseMatchedEvent(
                sessionId,
                occurredAtUtc,
                entry.Handle,
                entry.Definition.Id,
                matchedPhrase,
                text,
                isFinal);
        }

        return matches;
    }

    private sealed class Entry
    {
        private readonly Regex[]? _regexes;
        private readonly string[] _phrases;

        public Entry(PhraseTriggerHandle handle, PhraseTriggerDefinition definition)
        {
            Handle = handle;
            Definition = definition;
            _phrases = NormalizePhrases(definition);
            if (definition.MatchMode == PhraseMatchMode.Regex)
            {
                var options = definition.CaseSensitive ? RegexOptions.Compiled : RegexOptions.Compiled | RegexOptions.IgnoreCase;
                _regexes = Array.ConvertAll(definition.Phrases, phrase => new Regex(phrase, options));
            }
        }

        public PhraseTriggerHandle Handle { get; }

        public PhraseTriggerDefinition Definition { get; }

        public string? TryMatch(string text)
        {
            if (Definition.MatchMode == PhraseMatchMode.Regex)
            {
                if (_regexes == null)
                {
                    return null;
                }

                foreach (var regex in _regexes)
                {
                    var match = regex.Match(text);
                    if (match.Success)
                    {
                        return match.Value;
                    }
                }

                return null;
            }

            var candidate = Definition.CaseSensitive ? text : TextNormalizer.ToComparisonText(text);
            foreach (var phrase in _phrases)
            {
                if (Definition.MatchMode == PhraseMatchMode.Exact && candidate == phrase)
                {
                    return phrase;
                }

                if (Definition.MatchMode == PhraseMatchMode.Contains && candidate.Contains(phrase))
                {
                    return phrase;
                }
            }

            return null;
        }

        private static string[] NormalizePhrases(PhraseTriggerDefinition definition)
        {
            var phrases = new string[definition.Phrases.Length];
            for (var index = 0; index < definition.Phrases.Length; index++)
            {
                phrases[index] = definition.CaseSensitive
                    ? TextNormalizer.Normalize(definition.Phrases[index])
                    : TextNormalizer.ToComparisonText(definition.Phrases[index]);
            }

            return phrases;
        }
    }
}
