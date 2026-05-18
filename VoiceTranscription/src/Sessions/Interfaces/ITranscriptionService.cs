using System;
using System.Collections.Generic;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Interfaces;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Transcript;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Triggers.Identifiers;

namespace VoiceTranscription.Sessions.Interfaces;

/// <summary>
/// Exposes transcription state and subscription hooks for downstream mods.
/// </summary>
public interface ITranscriptionService {
    /// <summary>
    /// Gets a value indicating whether the engine currently has a usable local provider.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Gets the active immutable configuration snapshot.
    /// </summary>
    TranscriptionConfig CurrentConfig { get; }

    /// <summary>
    /// Gets the currently active session snapshot, if any.
    /// </summary>
    TranscriptSessionSnapshot? GetActiveSession();

    /// <summary>
    /// Gets the bounded recent session history.
    /// </summary>
    IReadOnlyList<TranscriptSessionSnapshot> GetRecentSessions();

    /// <summary>
    /// Gets the current worker status snapshot.
    /// </summary>
    WorkerStatusSnapshot? GetWorkerStatus();

    /// <summary>
    /// Registers an observer for transcription events.
    /// </summary>
    IDisposable Subscribe(ITranscriptObserver observer);

    /// <summary>
    /// Registers one callback for session-start events.
    /// </summary>
    IDisposable SubscribeSessionStarted(Action<TranscriptSessionStartedEvent> callback);

    /// <summary>
    /// Registers one callback for partial transcript events.
    /// </summary>
    IDisposable SubscribePartials(Action<TranscriptPartialEvent> callback);

    /// <summary>
    /// Registers one callback for final transcript events.
    /// </summary>
    IDisposable SubscribeFinals(Action<TranscriptFinalEvent> callback);

    /// <summary>
    /// Registers one callback for session-ended events.
    /// </summary>
    IDisposable SubscribeSessionEnded(Action<TranscriptSessionEndedEvent> callback);

    /// <summary>
    /// Registers one callback for phrase-match events.
    /// </summary>
    IDisposable SubscribePhraseMatches(Action<PhraseMatchedEvent> callback);

    /// <summary>
    /// Registers one callback for transcription errors.
    /// </summary>
    IDisposable SubscribeErrors(Action<TranscriptionErrorEvent> callback);

    /// <summary>
    /// Registers one callback for worker status changes.
    /// </summary>
    IDisposable SubscribeWorkerStatus(Action<WorkerStatusChangedEvent> callback);

    /// <summary>
    /// Registers a phrase trigger.
    /// </summary>
    PhraseTriggerHandle RegisterPhraseTrigger(PhraseTriggerDefinition definition);

    /// <summary>
    /// Registers a phrase trigger and invokes the callback whenever it matches.
    /// </summary>
    IDisposable RegisterPhraseTrigger(PhraseTriggerDefinition definition, Action<PhraseMatchedEvent> callback);

    /// <summary>
    /// Unregisters a phrase trigger if it is currently present.
    /// </summary>
    void UnregisterPhraseTrigger(PhraseTriggerHandle handle);
}
