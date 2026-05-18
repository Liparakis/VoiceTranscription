using System;
using System.Collections.Generic;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Identifiers;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Transcript;
using VoiceTranscription.Buffers;

namespace VoiceTranscription.Sessions;

/// <summary>
/// Holds mutable state for the currently active utterance session.
/// </summary>
internal sealed class ActiveTranscriptSession : IDisposable {
    private readonly List<TranscriptSegment> _segments = [];
    private readonly PooledAudioBuffer _audioBuffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActiveTranscriptSession"/> class.
    /// </summary>
    public ActiveTranscriptSession(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        TranscriptionSource source,
        TranscriptionSourceContext sourceContext,
        string language,
        DateTime startedAtUtc,
        int maxAudioBytes
    ) {
        SessionId = sessionId;
        LogicalStreamId = logicalStreamId;
        Source = source;
        SourceContext = sourceContext;
        Language = language;
        StartedAtUtc = startedAtUtc;
        LastFrameAtUtc = startedAtUtc;
        LastSpeechAtUtc = startedAtUtc;
        _audioBuffer = new PooledAudioBuffer(maxAudioBytes);
    }

    /// <summary>
    /// Gets the session identifier.
    /// </summary>
    public TranscriptSessionId SessionId { get; }

    /// <summary>
    /// Gets the configured language tag.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets the coarse transcription source for this logical stream.
    /// </summary>
    private TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the structured source context for this logical stream.
    /// </summary>
    private TranscriptionSourceContext SourceContext { get; }

    /// <summary>
    /// Gets the stable logical stream identifier.
    /// </summary>
    public LogicalStreamId LogicalStreamId { get; }

    /// <summary>
    /// Gets the session start timestamp.
    /// </summary>
    private DateTime StartedAtUtc { get; }

    /// <summary>
    /// Gets the most recent frame timestamp.
    /// </summary>
    private DateTime LastFrameAtUtc { get; set; }

    /// <summary>
    /// Gets the most recent speech frame timestamp.
    /// </summary>
    private DateTime LastSpeechAtUtc { get; set; }

    /// <summary>
    /// Gets the number of speech frames seen in this session.
    /// </summary>
    public int SpeechFrameCount { get; private set; }

    /// <summary>
    /// Gets the total speech duration accumulated across the logical stream.
    /// </summary>
    public int SpeechDurationMs { get; private set; }

    /// <summary>
    /// Gets the speech duration accumulated in the current live chunk.
    /// </summary>
    public int CurrentChunkSpeechDurationMs { get; private set; }

    /// <summary>
    /// Gets the total PCM byte count accumulated across the logical stream.
    /// </summary>
    public int StreamAudioBytes { get; private set; }

    /// <summary>
    /// Gets the PCM byte count currently buffered for the live chunk.
    /// </summary>
    public int CurrentChunkAudioBytes => _audioBuffer.AsMemory().Length;

    /// <summary>
    /// Gets the carried-over overlap byte count seeded into the current chunk for context.
    /// </summary>
    public int CurrentChunkOverlapAudioBytes { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a visible session-start event has already been published.
    /// </summary>
    public bool HasPublishedStart { get; private set; }

    /// <summary>
    /// Gets the latest partial transcript text.
    /// </summary>
    private string LatestPartialText { get; set; } = string.Empty;

    /// <summary>
    /// Gets the final transcript text.
    /// </summary>
    public string FinalText { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the current chunk index.
    /// </summary>
    public int CurrentChunkIndex { get; private set; } = 1;

    /// <summary>
    /// Gets the number of finalized chunks already emitted for this stream.
    /// </summary>
    public int FinalizedChunkCount { get; private set; }

    /// <summary>
    /// Gets the frame sample rate.
    /// </summary>
    public int SampleRate { get; private set; }

    /// <summary>
    /// Gets the frame channel count.
    /// </summary>
    public byte Channels { get; private set; }

    /// <summary>
    /// Gets the timestamp of the last partial attempt.
    /// </summary>
    private DateTime LastPartialAttemptUtc { get; set; } = DateTime.MinValue;

    /// <summary>
    /// Gets the observed wall-clock latency of the most recent completed partial request.
    /// </summary>
    private TimeSpan LastPartialLatency { get; set; } = TimeSpan.Zero;

    /// <summary>
    /// Gets a value indicating whether this session has completed at least one partial request.
    /// </summary>
    public bool HasObservedPartialLatency { get; private set; }

    /// <summary>
    /// Appends one frame to the session and updates session counters.
    /// </summary>
    public bool TryAppend(
        ReadOnlySpan<byte> frameBytes,
        int sampleRate,
        byte channels,
        int frameDurationMs,
        bool hasSpeech,
        DateTime receivedAtUtc
    ) {
        if (!_audioBuffer.TryAppend(frameBytes)) {
            return false;
        }

        SampleRate = sampleRate;
        Channels = channels;
        LastFrameAtUtc = receivedAtUtc;
        StreamAudioBytes += frameBytes.Length;

        if (!hasSpeech) {
            return true;
        }

        SpeechFrameCount++;
        SpeechDurationMs += frameDurationMs;
        CurrentChunkSpeechDurationMs += frameDurationMs;
        LastSpeechAtUtc = receivedAtUtc;

        return true;
    }

    /// <summary>
    /// Marks the session as visible to consumers.
    /// </summary>
    public void PublishStart() => HasPublishedStart = true;

    /// <summary>
    /// Returns a value indicating whether the session should now be visible to consumers.
    /// </summary>
    public bool ShouldPublishStart(int minSpeechFramesBeforeSession) =>
        !HasPublishedStart && SpeechFrameCount >= minSpeechFramesBeforeSession;

    /// <summary>
    /// Returns a value indicating whether the session exceeded the configured maximum duration.
    /// </summary>
    public bool ExceededMaxDuration(TimeSpan maxDuration) => LastFrameAtUtc - StartedAtUtc >= maxDuration;

    /// <summary>
    /// Returns a value indicating whether enough trailing silence has accumulated to finalize the session.
    /// </summary>
    public bool HasReachedTrailingSilence(TimeSpan trailingSilence) =>
        LastFrameAtUtc - LastSpeechAtUtc >= trailingSilence;

    /// <summary>
    /// Returns the buffered PCM audio.
    /// </summary>
    public ReadOnlyMemory<byte> GetAudio() => _audioBuffer.AsMemory();

    /// <summary>
    /// Returns the trailing buffered PCM audio for low-latency partial inference.
    /// </summary>
    public ReadOnlyMemory<byte> GetTrailingAudio(int maxLengthBytes) => _audioBuffer.AsTrailingMemory(maxLengthBytes);

    /// <summary>
    /// Gets the approximate duration of buffered audio in milliseconds.
    /// </summary>
    public int GetBufferedAudioDurationMs() {
        if (SampleRate <= 0 || Channels <= 0) {
            return 0;
        }

        var bytesPerSecond = SampleRate * Channels * 2;
        if (bytesPerSecond <= 0) {
            return 0;
        }

        return (int) (GetAudio().Length * 1000L / bytesPerSecond);
    }

    /// <summary>
    /// Gets the approximate duration of fresh chunk audio, excluding any carried overlap context.
    /// </summary>
    public int GetFreshChunkAudioDurationMs() {
        if (SampleRate <= 0 || Channels <= 0) {
            return 0;
        }

        var freshBytes = Math.Max(0, CurrentChunkAudioBytes - CurrentChunkOverlapAudioBytes);
        var bytesPerSecond = SampleRate * Channels * 2;
        if (bytesPerSecond <= 0) {
            return 0;
        }

        return (int) (freshBytes * 1000L / bytesPerSecond);
    }

    /// <summary>
    /// Gets the elapsed wall-clock duration of the logical stream.
    /// </summary>
    public int GetStreamElapsedMs() => (int) Math.Max(0d, (LastFrameAtUtc - StartedAtUtc).TotalMilliseconds);

    /// <summary>
    /// Returns a value indicating whether a new partial attempt is allowed.
    /// </summary>
    public bool CanAttemptPartial(DateTime utcNow, TimeSpan minInterval) =>
        utcNow - LastPartialAttemptUtc >= minInterval;

    /// <summary>
    /// Records that a partial attempt was made.
    /// </summary>
    public void RecordPartialAttempt(DateTime utcNow) => LastPartialAttemptUtc = utcNow;

    /// <summary>
    /// Records that a partial attempt completed and stores its observed latency.
    /// </summary>
    public void RecordPartialCompletion(TimeSpan latency) {
        LastPartialLatency = latency < TimeSpan.Zero ? TimeSpan.Zero : latency;
        HasObservedPartialLatency = true;
    }

    /// <summary>
    /// Gets the observed wall-clock latency of the most recent completed partial request.
    /// </summary>
    public TimeSpan GetLastPartialLatency() => LastPartialLatency;

    /// <summary>
    /// Begins a new live chunk after one chunk final has been emitted.
    /// </summary>
    public void BeginNextChunk(DateTime startedAtUtc, ReadOnlySpan<byte> overlapAudioBytes) {
        _audioBuffer.ReplaceWith(overlapAudioBytes);
        CurrentChunkSpeechDurationMs = 0;
        CurrentChunkOverlapAudioBytes = overlapAudioBytes.Length;
        LatestPartialText = string.Empty;
        LastPartialAttemptUtc = DateTime.MinValue;
        LastPartialLatency = TimeSpan.Zero;
        HasObservedPartialLatency = false;
        CurrentChunkIndex++;
    }

    /// <summary>
    /// Records a partial transcript if it changed.
    /// </summary>
    public TranscriptPartialEvent? UpdatePartial(string text, string normalizedText, DateTime receivedAtUtc) {
        if (string.IsNullOrEmpty(normalizedText) ||
            string.Equals(normalizedText, LatestPartialText, StringComparison.Ordinal)) {
            return null;
        }

        LatestPartialText = normalizedText;
        var sequence = _segments.Count + 1;
        _segments.Add(new TranscriptSegment(sequence, CurrentChunkIndex, text, isFinal: false, receivedAtUtc));
        return new TranscriptPartialEvent(
            CreateEventContext(receivedAtUtc),
            new TranscriptTextContext(text, normalizedText, isFinal: false, CurrentChunkIndex, sequence)
        );
    }

    /// <summary>
    /// Records the final transcript text.
    /// </summary>
    public TranscriptFinalEvent? UpdateFinal(
        string text,
        string normalizedText,
        DateTime receivedAtUtc,
        bool isChunkFinal,
        bool isStreamFinal
    ) {
        if (string.IsNullOrEmpty(normalizedText)) {
            if (isStreamFinal && FinalizedChunkCount == 0) {
                FinalText = string.Empty;
            }

            return null;
        }

        AppendToFinalText(normalizedText);
        var sequence = _segments.Count + 1;
        _segments.Add(new TranscriptSegment(sequence, CurrentChunkIndex, text, isFinal: true, receivedAtUtc));
        if (isChunkFinal) {
            FinalizedChunkCount++;
        }

        return new TranscriptFinalEvent(
            CreateEventContext(receivedAtUtc),
            new TranscriptTextContext(text, normalizedText, isFinal: true, CurrentChunkIndex, sequence),
            isChunkFinal,
            isStreamFinal
        );
    }

    public TranscriptEventContext CreateEventContext(DateTime occurredAtUtc) =>
        new(SessionId, LogicalStreamId, occurredAtUtc, Source, SourceContext);

    private void AppendToFinalText(string normalizedText) {
        if (string.IsNullOrWhiteSpace(normalizedText)) {
            return;
        }

        if (string.IsNullOrWhiteSpace(FinalText)) {
            FinalText = normalizedText;
            return;
        }

        FinalText = MergeChunkFinalText(FinalText, normalizedText);
    }

    private static string MergeChunkFinalText(string existingText, string incomingText) {
        var existingTokens = existingText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var incomingTokens = incomingText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (existingTokens.Length == 0 || incomingTokens.Length == 0) {
            return CollapseImmediateRepetition($"{existingText} {incomingText}".Trim());
        }

        var overlapTokenCount = FindOverlapTokenCount(existingTokens, incomingTokens);
        if (overlapTokenCount <= 0) {
            return CollapseImmediateRepetition($"{existingText} {incomingText}");
        }

        if (overlapTokenCount >= incomingTokens.Length) {
            return existingText;
        }

        var appendedSuffix = string.Join(
            " ", incomingTokens, overlapTokenCount, incomingTokens.Length - overlapTokenCount
        );
        return string.IsNullOrWhiteSpace(appendedSuffix)
            ? existingText
            : CollapseImmediateRepetition($"{existingText} {appendedSuffix}");
    }

    private static int FindOverlapTokenCount(string[] existingTokens, string[] incomingTokens) {
        var maxOverlap = Math.Min(Math.Min(existingTokens.Length, incomingTokens.Length), 8);
        for (var overlap = maxOverlap; overlap >= 1; overlap--) {
            var matches = true;
            for (var index = 0; index < overlap; index++) {
                var existingToken = existingTokens[existingTokens.Length - overlap + index];
                var incomingToken = incomingTokens[index];
                if (string.Equals(existingToken, incomingToken, StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                matches = false;
                break;
            }

            if (matches) {
                return overlap;
            }
        }

        return 0;
    }

    private static string CollapseImmediateRepetition(string text) {
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2) {
            return text;
        }

        var collapsed = new List<string>(tokens.Length);
        var index = 0;
        while (index < tokens.Length) {
            var repeatedPhraseLength = FindImmediateRepeatedPhraseLength(tokens, index);
            if (repeatedPhraseLength > 0) {
                for (var tokenIndex = 0; tokenIndex < repeatedPhraseLength; tokenIndex++) {
                    collapsed.Add(tokens[index + tokenIndex]);
                }

                index += repeatedPhraseLength * 2;
                continue;
            }

            collapsed.Add(tokens[index]);
            index++;
        }

        return string.Join(" ", collapsed);
    }

    private static int FindImmediateRepeatedPhraseLength(string[] tokens, int startIndex) {
        var remaining = tokens.Length - startIndex;
        var maxPhraseLength = Math.Min(3, remaining / 2);
        for (var phraseLength = maxPhraseLength; phraseLength >= 1; phraseLength--) {
            var matches = true;
            for (var offset = 0; offset < phraseLength; offset++) {
                if (string.Equals(
                        tokens[startIndex + offset],
                        tokens[startIndex + phraseLength + offset],
                        StringComparison.OrdinalIgnoreCase
                    )) {
                    continue;
                }

                matches = false;
                break;
            }

            if (matches) {
                return phraseLength;
            }
        }

        return 0;
    }

    /// <summary>
    /// Builds an immutable session snapshot.
    /// </summary>
    public TranscriptSessionSnapshot CreateSnapshot(bool isActive, bool wasDiscarded, DateTime? endedAtUtc) {
        return new TranscriptSessionSnapshot(
            new TranscriptSessionContext(
                SessionId,
                LogicalStreamId,
                StartedAtUtc,
                endedAtUtc,
                isActive,
                wasDiscarded,
                Source,
                SourceContext,
                Language
            ),
            new TranscriptSessionTextState(
                FinalText,
                LatestPartialText,
                CurrentChunkIndex,
                FinalizedChunkCount,
                _segments.ToArray()
            )
        );
    }

    /// <inheritdoc />
    public void Dispose() => _audioBuffer.Dispose();
}
