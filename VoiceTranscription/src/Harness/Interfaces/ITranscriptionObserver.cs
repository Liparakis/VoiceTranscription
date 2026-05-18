using VoiceTranscription.Api;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Sessions.Interfaces;

namespace VoiceTranscription.Harness.Interfaces;

/// <summary>
/// Receives transcription lifecycle events from <see cref="ITranscriptionService"/>.
/// </summary>
public interface ITranscriptionObserver {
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
