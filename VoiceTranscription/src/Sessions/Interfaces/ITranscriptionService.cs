using System;
using System.Collections.Generic;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Types;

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
