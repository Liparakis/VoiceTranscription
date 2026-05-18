using System;
using System.Text.RegularExpressions;
using System.Threading;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Transcript;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Triggers.Enums;
using VoiceTranscription.Api.Triggers.Identifiers;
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
    /// </summary>
    public PhraseTriggerHandle Register(PhraseTriggerDefinition definition) {
        var handle = new PhraseTriggerHandle(Interlocked.Increment(ref _nextHandleValue));
        AddEntry(new Entry(handle, definition, callback: null));
        return handle;
    }

    /// <summary>
    /// Registers a phrase trigger definition with a direct callback.
    /// </summary>
    public IDisposable Register(PhraseTriggerDefinition definition, Action<PhraseMatchedEvent> callback) {
        if (callback == null) {
            throw new ArgumentNullException(nameof(callback));
        }

        var handle = new PhraseTriggerHandle(Interlocked.Increment(ref _nextHandleValue));
        AddEntry(new Entry(handle, definition, callback));
        return new RegisteredRoute(this, handle);
    }

    /// <summary>
    /// Removes the entry associated with <paramref name="handle"/>, if it exists.
    /// </summary>
    public void Unregister(PhraseTriggerHandle handle) {
        while (true) {
            var current = Volatile.Read(ref _entries);
            var index = Array.FindIndex(current, entry => entry.Handle == handle);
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

            if (Interlocked.CompareExchange(ref _entries, updated, current) == current) {
                return;
            }
        }
    }

    /// <summary>
    /// Evaluates transcript text against all registered triggers.
    /// </summary>
    public PhraseMatchedEvent[] Evaluate(
        TranscriptEventContext eventContext,
        string text,
        string normalizedText,
        int chunkIndex,
        bool isFinal
    ) {
        var entries = Volatile.Read(ref _entries);
        if (entries.Length == 0 || (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(normalizedText))) {
            return [];
        }

        var rawComparisonText = TextNormalizer.ToComparisonText(text);
        var normalizedComparisonText = TextNormalizer.ToComparisonText(normalizedText);
        var matches = new PhraseMatchedEvent[entries.Length];
        var count = 0;

        foreach (var entry in entries) {
            switch (isFinal) {
                case true when !entry.Definition.FireOnFinal:
                case false when !entry.Definition.FireOnPartial:
                    continue;
            }

            if (!entry.Definition.SourceFilter.Matches(eventContext.SourceContext)) continue;

            var matchResult = entry.TryMatch(text, normalizedText, rawComparisonText, normalizedComparisonText);
            if (!matchResult.HasValue) continue;

            var matchEvent = new PhraseMatchedEvent(
                eventContext,
                new TranscriptTextContext(text, normalizedText, isFinal, chunkIndex, sequence: 0),
                entry.Handle,
                entry.Definition.Id,
                matchResult.Value.MatchedPhrase,
                matchResult.Value.ScorePercent
            );
            matches[count++] = matchEvent;
            entry.Invoke(matchEvent);
        }

        return count == entries.Length ? matches : matches[..count];
    }

    private void AddEntry(Entry entry) {
        while (true) {
            var current = Volatile.Read(ref _entries);
            var updated = new Entry[current.Length + 1];
            Array.Copy(current, updated, current.Length);
            updated[current.Length] = entry;

            if (Interlocked.CompareExchange(ref _entries, updated, current) == current) {
                return;
            }
        }
    }

    private sealed class Entry {
        private readonly Regex[]? _regexes;
        private readonly string[] _phrases;
        private readonly Action<PhraseMatchedEvent>? _callback;

        public Entry(
            PhraseTriggerHandle handle,
            PhraseTriggerDefinition definition,
            Action<PhraseMatchedEvent>? callback
        ) {
            Handle = handle;
            Definition = definition;
            _callback = callback;
            _phrases = NormalizePhrases(definition);

            if (definition.MatchMode != PhraseMatchMode.Regex) {
                return;
            }

            var options = definition.CaseSensitive
                ? RegexOptions.Compiled
                : RegexOptions.Compiled | RegexOptions.IgnoreCase;
            _regexes = Array.ConvertAll(definition.Phrases, phrase => new Regex(phrase, options));
        }

        public PhraseTriggerHandle Handle { get; }

        public PhraseTriggerDefinition Definition { get; }

        public void Invoke(PhraseMatchedEvent matchEvent) => _callback?.Invoke(matchEvent);

        public MatchResult? TryMatch(
            string rawText,
            string normalizedText,
            string rawComparisonText,
            string normalizedComparisonText
        ) {
            var candidateText = Definition.TextKind == TranscriptTextKind.Raw ? rawText : normalizedText;
            var candidateComparisonText = Definition.TextKind == TranscriptTextKind.Raw
                ? rawComparisonText
                : normalizedComparisonText;

            switch (Definition.MatchMode) {
                case PhraseMatchMode.Regex when _regexes == null:
                    return null;
                case PhraseMatchMode.Regex: {
                    foreach (var regex in _regexes) {
                        var match = regex.Match(candidateText);
                        if (match.Success) return new MatchResult(match.Value, 100);
                    }

                    return null;
                }
                case PhraseMatchMode.Fuzzy:
                    return TryFuzzyMatch(candidateText, candidateComparisonText);
            }

            var candidate = Definition.CaseSensitive ? candidateText : candidateComparisonText;
            var isExact = Definition.MatchMode == PhraseMatchMode.Exact;
            foreach (var phrase in _phrases) {
                if (isExact ? candidate == phrase : candidate.Contains(phrase)) {
                    return new MatchResult(phrase, 100);
                }
            }

            return null;
        }

        private MatchResult? TryFuzzyMatch(string candidateText, string candidateComparisonText) {
            var candidate = Definition.CaseSensitive ? candidateText : candidateComparisonText;
            var bestScore = 0;
            string? bestPhrase = null;

            foreach (var phrase in _phrases) {
                var score = ComputeSimilarityPercent(candidate, phrase);
                if (score <= bestScore) {
                    continue;
                }

                bestScore = score;
                bestPhrase = phrase;
            }

            if (bestPhrase == null || bestScore < Definition.FuzzyThresholdPercent) {
                return null;
            }

            return new MatchResult(bestPhrase, bestScore);
        }

        private static string[] NormalizePhrases(PhraseTriggerDefinition definition) {
            var phrases = new string[definition.Phrases.Length];
            for (var index = 0; index < definition.Phrases.Length; index++) {
                phrases[index] = definition.CaseSensitive
                    ? TextNormalizer.Normalize(definition.Phrases[index])
                    : TextNormalizer.ToComparisonText(definition.Phrases[index]);
            }

            return phrases;
        }

        private static int ComputeSimilarityPercent(string candidate, string phrase) {
            if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(phrase)) {
                return 0;
            }

            var distance = ComputeLevenshteinDistance(candidate, phrase);
            var basis = Math.Max(candidate.Length, phrase.Length);
            return Math.Max(0, 100 - (int) Math.Round(distance * 100d / basis));
        }

        private static int ComputeLevenshteinDistance(string left, string right) {
            var previous = new int[right.Length + 1];
            var current = new int[right.Length + 1];

            for (var index = 0; index <= right.Length; index++) {
                previous[index] = index;
            }

            for (var row = 1; row <= left.Length; row++) {
                current[0] = row;
                for (var column = 1; column <= right.Length; column++) {
                    var substitutionCost = left[row - 1] == right[column - 1] ? 0 : 1;
                    current[column] = Math.Min(
                        Math.Min(current[column - 1] + 1, previous[column] + 1),
                        previous[column - 1] + substitutionCost
                    );
                }

                (previous, current) = (current, previous);
            }

            return previous[right.Length];
        }
    }

    private sealed class RegisteredRoute : IDisposable {
        private readonly PhraseTriggerRegistry _registry;
        private readonly PhraseTriggerHandle _handle;
        private int _disposed;

        public RegisteredRoute(PhraseTriggerRegistry registry, PhraseTriggerHandle handle) {
            _registry = registry;
            _handle = handle;
        }

        public void Dispose() {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) {
                return;
            }

            _registry.Unregister(_handle);
        }
    }

    private readonly struct MatchResult {
        public MatchResult(string matchedPhrase, int scorePercent) {
            MatchedPhrase = matchedPhrase;
            ScorePercent = scorePercent;
        }

        public string MatchedPhrase { get; }

        public int ScorePercent { get; }
    }
}
