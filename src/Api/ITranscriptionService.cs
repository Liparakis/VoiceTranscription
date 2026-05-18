using System;
using System.Collections.Generic;

namespace VoiceTranscription.Api;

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
    IDisposable Subscribe(ITranscriptionObserver observer);

    /// <summary>
    /// Registers a phrase trigger.
    /// </summary>
    PhraseTriggerHandle RegisterPhraseTrigger(PhraseTriggerDefinition definition);

    /// <summary>
    /// Unregisters a phrase trigger if it is currently present.
    /// </summary>
    void UnregisterPhraseTrigger(PhraseTriggerHandle handle);
}
