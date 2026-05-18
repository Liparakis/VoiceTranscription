using System;
using System.Text.RegularExpressions;
using System.Threading;
using VoiceTranscription.Api.Types;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Utilities;

namespace VoiceTranscription.Triggers;

/// <summary>
/// Thread-safe copy-on-write registry for phrase triggers.
/// </summary>
internal sealed class PhraseTriggerRegistry {
    /// <summary>
    /// Monotonically increasing counter used to generate unique handle values.
    /// Incremented atomically via <see cref="Interlocked.Increment(ref long)"/>.
    /// </summary>
    private long _nextHandleValue;

    /// <summary>
    /// The live entry array. All reads and writes go through <see cref="Volatile"/> or
    /// <see cref="Interlocked.CompareExchange{T}"/> to ensure visibility across threads.
    /// </summary>
    private Entry[] _entries = [];

    /// <summary>
    /// Registers a phrase trigger definition and returns a stable handle for later removal.
    /// Thread-safe via a CAS spin loop: builds a new array each attempt and swaps it in
    /// only if the reference has not changed since the snapshot was taken.
    /// </summary>
    public PhraseTriggerHandle Register(PhraseTriggerDefinition definition) {
        var handle = new PhraseTriggerHandle(Interlocked.Increment(ref _nextHandleValue));
        var entry = new Entry(handle, definition);

        while (true) {
            var current = Volatile.Read(ref _entries);
            var updated = new Entry[current.Length + 1];
            Array.Copy(current, updated, current.Length);
            updated[current.Length] = entry;

            if (Interlocked.CompareExchange(ref _entries, updated, current) == current) {
                return handle;
            }
        }
    }

    /// <summary>
    /// Removes the entry associated with <paramref name="handle"/>, if it exists.
    /// Thread-safe via a CAS spin loop. Concurrent unregistration of the same handle
    /// is safe: the second attempt will find no matching index and exit immediately.
    /// </summary>
    public void Unregister(PhraseTriggerHandle handle) {
        while (true) {
            var current = Volatile.Read(ref _entries);
            var index = Array.FindIndex(current, entry => entry.Handle == handle);

            // Handle was already removed or never registered — nothing to do.
            if (index < 0) {
                return;
            }

            var updated = new Entry[current.Length - 1];
            if (index > 0) {
                Array.Copy(current, 0, updated, 0, index);
            }

            if (index < current.Length - 1) {
                Array.Copy(current, index + 1, updated, index, current.Length - index - 1);
            }

            // If another thread modified _entries between our read and now, retry.
            if (Interlocked.CompareExchange(ref _entries, updated, current) == current) {
                return;
            }
        }
    }

    /// <summary>
    /// Evaluates <paramref name="text"/> against all registered triggers and returns
    /// every trigger that matched. Returns an empty array if there are no entries or
    /// the input is empty.
    /// <para>
    /// <paramref name="text"/> is normalized to a comparison form once and reused
    /// across all entries to avoid redundant allocations per entry.
    /// The result array is pre-allocated to the entry count (worst case) and sliced
    /// down to the actual match count, producing at most one allocation per call.
    /// </para>
    /// </summary>
    public PhraseMatchedEvent[] Evaluate(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        string text,
        bool isFinal,
        DateTime occurredAtUtc
    ) {
        var entries = Volatile.Read(ref _entries);
        if (entries.Length == 0 || string.IsNullOrEmpty(text)) {
            return [];
        }

        // Normalize once here; entries that are case-insensitive will use this
        // pre-lowercased form instead of recomputing it per entry.
        var comparisonText = TextNormalizer.ToComparisonText(text);

        // Pre-allocate to worst case (all entries match) to avoid per-match resizing.
        var matches = new PhraseMatchedEvent[entries.Length];
        var count = 0;

        foreach (var entry in entries) {
            // Skip entries whose fire conditions do not match the finality of this transcript.
            if (isFinal && !entry.Definition.FireOnFinal) continue;
            if (!isFinal && !entry.Definition.FireOnPartial) continue;

            var matchedPhrase = entry.TryMatch(text, comparisonText);
            if (matchedPhrase == null) continue;

            matches[count++] = new PhraseMatchedEvent(
                sessionId,
                logicalStreamId,
                occurredAtUtc,
                entry.Handle,
                entry.Definition.Id,
                matchedPhrase,
                text,
                isFinal
            );
        }

        // Return the full array if every slot was used; otherwise slice to actual count.
        return count == entries.Length ? matches : matches[..count];
    }

    /// <summary>
    /// Represents a single registered trigger, pre-processing phrases and regexes at
    /// construction time so <see cref="TryMatch"/> remains allocation-free on the hot path.
    /// </summary>
    private sealed class Entry {
        /// <summary>
        /// Compiled regexes built from <see cref="PhraseTriggerDefinition.Phrases"/> when
        /// <see cref="PhraseTriggerDefinition.MatchMode"/> is <see cref="PhraseMatchMode.Regex"/>.
        /// Null for all other match modes.
        /// </summary>
        private readonly Regex[]? _regexes;

        /// <summary>
        /// Normalized phrase strings used for <see cref="PhraseMatchMode.Exact"/> and
        /// <see cref="PhraseMatchMode.Contains"/> matching. Already lowercased if the
        /// definition is case-insensitive, so no runtime normalization is needed during matching.
        /// </summary>
        private readonly string[] _phrases;

        /// <summary>
        /// Initializes the entry, pre-normalizing phrases and pre-compiling regexes.
        /// </summary>
        public Entry(PhraseTriggerHandle handle, PhraseTriggerDefinition definition) {
            Handle = handle;
            Definition = definition;
            _phrases = NormalizePhrases(definition);

            if (definition.MatchMode != PhraseMatchMode.Regex) {
                return;
            }

            var options = definition.CaseSensitive
                ? RegexOptions.Compiled
                : RegexOptions.Compiled | RegexOptions.IgnoreCase;

            _regexes = Array.ConvertAll(definition.Phrases, phrase => new Regex(phrase, options));
        }

        /// <summary>
        /// The stable identifier returned to the caller when this trigger was registered.
        /// </summary>
        public PhraseTriggerHandle Handle { get; }

        /// <summary>
        /// The original trigger definition, including match mode, fire conditions, and phrase list.
        /// </summary>
        public PhraseTriggerDefinition Definition { get; }

        /// <summary>
        /// Attempts to match <paramref name="text"/> against this entry's phrases or regexes.
        /// Returns the matched phrase or pattern value on success, or <c>null</c> if no match.
        /// <para>
        /// <paramref name="comparisonText"/> is the pre-lowercased form of <paramref name="text"/>,
        /// computed once by the caller and reused here to avoid redundant normalization per entry.
        /// </para>
        /// </summary>
        public string? TryMatch(string text, string comparisonText) {
            if (Definition.MatchMode == PhraseMatchMode.Regex) {
                if (_regexes == null) return null;

                foreach (var regex in _regexes) {
                    var match = regex.Match(text);
                    if (match.Success) return match.Value;
                }

                return null;
            }

            // Use the pre-lowercased comparison form for case-insensitive definitions;
            // raw text for case-sensitive ones. _phrases was normalized to match at construction.
            var candidate = Definition.CaseSensitive ? text : comparisonText;

            // Hoist the MatchMode check outside the loop — it is constant per entry.
            var isExact = Definition.MatchMode == PhraseMatchMode.Exact;
            foreach (var phrase in _phrases) {
                if (isExact ? candidate == phrase : candidate.Contains(phrase)) {
                    return phrase;
                }
            }

            return null;
        }

        /// <summary>
        /// Normalizes each phrase in <paramref name="definition"/> at construction time.
        /// Case-insensitive definitions are lowercased here so matching never needs to
        /// allocate or transform strings at evaluation time.
        /// </summary>
        private static string[] NormalizePhrases(PhraseTriggerDefinition definition) {
            var phrases = new string[definition.Phrases.Length];
            for (var index = 0; index < definition.Phrases.Length; index++) {
                phrases[index] = definition.CaseSensitive
                    ? TextNormalizer.Normalize(definition.Phrases[index])
                    : TextNormalizer.ToComparisonText(definition.Phrases[index]);
            }

            return phrases;
        }
    }
}
