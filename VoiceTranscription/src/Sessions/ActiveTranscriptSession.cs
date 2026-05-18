using System;
using System.Collections.Generic;
using VoiceTranscription.Api;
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
        string language,
        DateTime startedAtUtc,
        int maxAudioBytes
    ) {
        SessionId = sessionId;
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

        if (!hasSpeech) {
            return true;
        }

        SpeechFrameCount++;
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
    /// Records a partial transcript if it changed.
    /// </summary>
    public TranscriptPartialEvent? UpdatePartial(string text, string normalizedText, DateTime receivedAtUtc) {
        if (string.IsNullOrEmpty(normalizedText) ||
            string.Equals(normalizedText, LatestPartialText, StringComparison.Ordinal)) {
            return null;
        }

        LatestPartialText = normalizedText;
        var sequence = _segments.Count + 1;
        _segments.Add(new TranscriptSegment(sequence, text, isFinal: false, receivedAtUtc));
        return new TranscriptPartialEvent(SessionId, receivedAtUtc, text, normalizedText, sequence);
    }

    /// <summary>
    /// Records the final transcript text.
    /// </summary>
    public TranscriptFinalEvent? UpdateFinal(string text, string normalizedText, DateTime receivedAtUtc) {
        if (string.IsNullOrEmpty(normalizedText)) {
            FinalText = string.Empty;
            return null;
        }

        FinalText = normalizedText;
        var sequence = _segments.Count + 1;
        _segments.Add(new TranscriptSegment(sequence, text, isFinal: true, receivedAtUtc));
        return new TranscriptFinalEvent(SessionId, receivedAtUtc, text, normalizedText, sequence);
    }

    /// <summary>
    /// Builds an immutable session snapshot.
    /// </summary>
    public TranscriptSessionSnapshot CreateSnapshot(bool isActive, bool wasDiscarded, DateTime? endedAtUtc) {
        return new TranscriptSessionSnapshot(
            SessionId,
            StartedAtUtc,
            endedAtUtc,
            isActive,
            wasDiscarded,
            TranscriptionSource.LocalMicrophone,
            Language,
            FinalText,
            LatestPartialText,
            _segments.ToArray()
        );
    }

    /// <inheritdoc />
    public void Dispose() => _audioBuffer.Dispose();
}
