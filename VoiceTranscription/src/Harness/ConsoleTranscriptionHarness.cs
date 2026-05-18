using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Harness.Interfaces;

namespace VoiceTranscription.Harness;

/// <summary>
/// Simple built-in harness that logs transcription activity to the BepInEx console.
/// </summary>
internal sealed class ConsoleTranscriptionHarness : ITranscriptionObserver {
    private readonly ManualLogSource _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleTranscriptionHarness"/> class.
    /// </summary>
    public ConsoleTranscriptionHarness(ManualLogSource logger) {
        _logger = logger;
    }

    /// <inheritdoc />
    public void OnSessionStarted(TranscriptSessionStartedEvent eventArgs) {
        _logger.LogInfo(
            $"[Harness] Session {eventArgs.SessionId} stream={eventArgs.LogicalStreamId} " +
            $"started ({eventArgs.Source}, {eventArgs.Language})."
        );
    }

    /// <inheritdoc />
    public void OnPartialResult(TranscriptPartialEvent eventArgs) {
        _logger.LogInfo($"[Harness] Partial #{eventArgs.Sequence}: {eventArgs.Text}");
    }

    /// <inheritdoc />
    public void OnFinalResult(TranscriptFinalEvent eventArgs) {
        _logger.LogInfo(
            $"[Harness] Final #{eventArgs.Sequence} stream={eventArgs.LogicalStreamId} " +
            $"chunk={eventArgs.ChunkIndex} chunkFinal={eventArgs.IsChunkFinal} " +
            $"streamFinal={eventArgs.IsStreamFinal}: {eventArgs.Text}"
        );
    }

    /// <inheritdoc />
    public void OnSessionEnded(TranscriptSessionEndedEvent eventArgs) {
        if (eventArgs.WasDiscarded) {
            _logger.LogDebug($"[Harness] Session {eventArgs.SessionId} stream={eventArgs.LogicalStreamId} discarded.");
            return;
        }

        _logger.LogInfo(
            $"[Harness] Session {eventArgs.SessionId} stream={eventArgs.LogicalStreamId} " +
            $"completed. Final text: {eventArgs.FinalText}"
        );
    }

    /// <inheritdoc />
    public void OnPhraseMatched(PhraseMatchedEvent eventArgs) {
        _logger.LogInfo($"[Harness] Phrase trigger '{eventArgs.TriggerId}' matched '{eventArgs.MatchedPhrase}'.");
    }

    /// <inheritdoc />
    public void OnEngineError(TranscriptionErrorEvent eventArgs) {
        _logger.LogWarning($"[Harness] Engine error: {eventArgs.Message}");
    }

    private string? _lastStatusLog;

    /// <inheritdoc />
    public void OnWorkerStatusChanged(WorkerStatusChangedEvent eventArgs) {
        var snapshot = eventArgs.Snapshot;
        var details = $"state={snapshot.State}, model={snapshot.ActiveModelPreset}, backend={snapshot.ActualBackend}";

        string logMessage;
        if (!string.IsNullOrWhiteSpace(snapshot.LastError)) {
            logMessage = $"[Harness] Worker status changed: {details}, error={snapshot.LastError}";
        } else if (!string.IsNullOrWhiteSpace(snapshot.LastWarning)) {
            logMessage = $"[Harness] Worker status changed: {details}, warning={snapshot.LastWarning}";
        } else {
            logMessage = $"[Harness] Worker status changed: {details}";
        }

        if (_lastStatusLog == logMessage) {
            return;
        }

        _lastStatusLog = logMessage;

        if (!string.IsNullOrWhiteSpace(snapshot.LastError) || !string.IsNullOrWhiteSpace(snapshot.LastWarning)) {
            _logger.LogWarning(logMessage);
        } else {
            _logger.LogInfo(logMessage);
        }
    }
}
