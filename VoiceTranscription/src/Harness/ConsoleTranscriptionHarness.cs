using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Interfaces;

namespace VoiceTranscription.Harness;

/// <summary>
/// Simple built-in harness that logs transcription activity to the BepInEx console.
/// </summary>
internal sealed class ConsoleTranscriptionHarness : ITranscriptObserver {
    private readonly ManualLogSource _logger;
    private string? _lastStatusLog;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleTranscriptionHarness"/> class.
    /// </summary>
    public ConsoleTranscriptionHarness(ManualLogSource logger) {
        _logger = logger;
    }

    /// <inheritdoc/>
    public void OnSessionStarted(TranscriptSessionStartedEvent eventArgs) {
        _logger.LogInfo(
            $"[Harness] Session {eventArgs.Context.SessionId} stream={eventArgs.Context.LogicalStreamId} " +
            $"started ({eventArgs.Context.Source}, {eventArgs.Language})."
        );
    }

    /// <inheritdoc/>
    public void OnPartialResult(TranscriptPartialEvent eventArgs) {
        _logger.LogInfo($"[Harness] Partial #{eventArgs.TextContext.Sequence}: {eventArgs.TextContext.Text}");
    }

    /// <inheritdoc/>
    public void OnFinalResult(TranscriptFinalEvent eventArgs) {
        _logger.LogInfo(
            $"[Harness] Final #{eventArgs.TextContext.Sequence} stream={eventArgs.Context.LogicalStreamId} " +
            $"chunk={eventArgs.TextContext.ChunkIndex} chunkFinal={eventArgs.IsChunkFinal} " +
            $"streamFinal={eventArgs.IsStreamFinal}: {eventArgs.TextContext.Text}"
        );
    }

    /// <inheritdoc/>
    public void OnSessionEnded(TranscriptSessionEndedEvent eventArgs) {
        if (eventArgs.WasDiscarded) {
            _logger.LogDebug(
                $"[Harness] Session {eventArgs.Context.SessionId} stream={eventArgs.Context.LogicalStreamId} discarded."
            );
            return;
        }

        _logger.LogInfo(
            $"[Harness] Session {eventArgs.Context.SessionId} stream={eventArgs.Context.LogicalStreamId} " +
            $"completed. Final text: {eventArgs.FinalText}"
        );
    }

    /// <inheritdoc/>
    public void OnPhraseMatched(PhraseMatchedEvent eventArgs) {
        _logger.LogInfo($"[Harness] Phrase trigger '{eventArgs.TriggerId}' matched '{eventArgs.MatchedPhrase}'.");
    }

    /// <inheritdoc/>
    public void OnEngineError(TranscriptionErrorEvent eventArgs) {
        _logger.LogWarning($"[Harness] Engine error: {eventArgs.Message}");
    }

    /// <inheritdoc/>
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
