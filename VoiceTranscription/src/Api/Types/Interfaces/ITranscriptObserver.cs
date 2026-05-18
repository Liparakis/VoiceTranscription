using VoiceTranscription.Api.Events;

namespace VoiceTranscription.Api.Interfaces;

/// <summary>
/// Receives read-only transcript lifecycle events from the transcription service.
/// </summary>
public interface ITranscriptObserver {
    /// <summary>
    /// Called when a speech session becomes active and starts producing transcript updates.
    /// </summary>
    void OnSessionStarted(TranscriptSessionStartedEvent eventArgs);

    /// <summary>
    /// Called when an incremental transcript update is available.
    /// </summary>
    void OnPartialResult(TranscriptPartialEvent eventArgs);

    /// <summary>
    /// Called when a finalized transcript is available for a session.
    /// </summary>
    void OnFinalResult(TranscriptFinalEvent eventArgs);

    /// <summary>
    /// Called when a session ends, regardless of whether it produced a usable final transcript.
    /// </summary>
    void OnSessionEnded(TranscriptSessionEndedEvent eventArgs);

    /// <summary>
    /// Called when a phrase trigger matches the current transcript.
    /// </summary>
    void OnPhraseMatched(PhraseMatchedEvent eventArgs);

    /// <summary>
    /// Called when the engine encounters an operational error or drops work.
    /// </summary>
    void OnEngineError(TranscriptionErrorEvent eventArgs);

    /// <summary>
    /// Called when the external worker status changes.
    /// </summary>
    void OnWorkerStatusChanged(WorkerStatusChangedEvent eventArgs);
}
