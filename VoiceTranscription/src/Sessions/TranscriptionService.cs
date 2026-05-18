using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Logging;
using VoiceTranscription.Api.Types;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Harness.Interfaces;
using VoiceTranscription.Sessions.Interfaces;
using VoiceTranscription.Triggers;

namespace VoiceTranscription.Sessions;

/// <summary>
/// Coordinates observer dispatch, active-session state, and bounded history for consumers.
/// </summary>
internal sealed class TranscriptionService : ITranscriptionService {
    private readonly ManualLogSource _logger;
    private readonly PhraseTriggerRegistry _phraseTriggers;
    private readonly TranscriptHistoryStore _historyStore;
    private ITranscriptionObserver[] _observers = [];
    private TranscriptSessionSnapshot? _activeSession;
    private WorkerStatusSnapshot? _workerStatus;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptionService"/> class.
    /// </summary>
    public TranscriptionService(TranscriptionConfig config, ManualLogSource logger) {
        CurrentConfig = config;
        _logger = logger;
        _phraseTriggers = new PhraseTriggerRegistry();
        _historyStore = new TranscriptHistoryStore(config.MaxHistorySessions);
    }

    /// <inheritdoc />
    public bool IsAvailable { get; private set; }

    /// <inheritdoc />
    public TranscriptionConfig CurrentConfig { get; }

    /// <inheritdoc />
    public TranscriptSessionSnapshot? GetActiveSession() => Volatile.Read(ref _activeSession);

    /// <inheritdoc />
    public IReadOnlyList<TranscriptSessionSnapshot> GetRecentSessions() => _historyStore.GetSnapshot();

    /// <inheritdoc />
    public WorkerStatusSnapshot? GetWorkerStatus() => Volatile.Read(ref _workerStatus);

    /// <inheritdoc />
    public IDisposable Subscribe(ITranscriptionObserver observer) {
        if (observer == null) {
            throw new ArgumentNullException(nameof(observer));
        }

        while (true) {
            var current = Volatile.Read(ref _observers);
            var updated = new ITranscriptionObserver[current.Length + 1];
            Array.Copy(current, updated, current.Length);
            updated[current.Length] = observer;

            if (Interlocked.CompareExchange(ref _observers, updated, current) == current) {
                return new ObserverSubscription(() => Unsubscribe(observer));
            }
        }
    }

    /// <inheritdoc />
    public PhraseTriggerHandle RegisterPhraseTrigger(PhraseTriggerDefinition definition) =>
        _phraseTriggers.Register(definition);

    /// <inheritdoc />
    public void UnregisterPhraseTrigger(PhraseTriggerHandle handle) => _phraseTriggers.Unregister(handle);

    /// <summary>
    /// Updates the externally visible availability state.
    /// </summary>
    public void SetAvailability(bool isAvailable) => IsAvailable = isAvailable;

    /// <summary>
    /// Publishes a session-start event.
    /// </summary>
    public void PublishSessionStarted(TranscriptSessionStartedEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, snapshot);
        Dispatch(observer => observer.OnSessionStarted(eventArgs));
    }

    /// <summary>
    /// Publishes a partial transcript update and associated phrase matches.
    /// </summary>
    public void PublishPartial(TranscriptPartialEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, snapshot);
        Dispatch(observer => observer.OnPartialResult(eventArgs));
        PublishPhraseMatches(
            eventArgs.SessionId,
            eventArgs.LogicalStreamId,
            eventArgs.Text,
            isFinal: false,
            eventArgs.ReceivedAtUtc
        );
    }

    /// <summary>
    /// Publishes a final transcript update and associated phrase matches.
    /// </summary>
    public void PublishFinal(TranscriptFinalEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, snapshot);
        Dispatch(observer => observer.OnFinalResult(eventArgs));
        PublishPhraseMatches(
            eventArgs.SessionId,
            eventArgs.LogicalStreamId,
            eventArgs.Text,
            isFinal: true,
            eventArgs.ReceivedAtUtc
        );
    }

    /// <summary>
    /// Publishes a session-ended event and stores eligible history.
    /// </summary>
    public void PublishSessionEnded(TranscriptSessionEndedEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, null);
        if (!snapshot.WasDiscarded) {
            _historyStore.Add(snapshot);
        }

        Dispatch(observer => observer.OnSessionEnded(eventArgs));
    }

    /// <summary>
    /// Publishes an engine error to all observers.
    /// </summary>
    public void PublishError(string message, Exception? exception = null) {
        var eventArgs = new TranscriptionErrorEvent(DateTime.UtcNow, message, exception);
        _logger.LogWarning(exception == null ? message : $"{message}\n{exception}");
        Dispatch(observer => observer.OnEngineError(eventArgs));
    }

    /// <summary>
    /// Publishes one worker status change.
    /// </summary>
    public void PublishWorkerStatus(WorkerStatusSnapshot snapshot) {
        Volatile.Write(ref _workerStatus, snapshot);
        IsAvailable = snapshot.State is WorkerLifecycleState.Running or WorkerLifecycleState.Degraded;
        var eventArgs = new WorkerStatusChangedEvent(snapshot);
        Dispatch(observer => observer.OnWorkerStatusChanged(eventArgs));
    }

    /// <summary>
    /// Updates the active snapshot without emitting observer events.
    /// </summary>
    public void UpdateActiveSessionSnapshot(TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, snapshot);
    }

    private void Unsubscribe(ITranscriptionObserver observer) {
        while (true) {
            var current = Volatile.Read(ref _observers);
            var index = Array.IndexOf(current, observer);
            if (index < 0) {
                return;
            }

            var updated = new ITranscriptionObserver[current.Length - 1];
            if (index > 0) {
                Array.Copy(current, 0, updated, 0, index);
            }

            if (index < current.Length - 1) {
                Array.Copy(current, index + 1, updated, index, current.Length - index - 1);
            }

            if (Interlocked.CompareExchange(ref _observers, updated, current) == current) {
                return;
            }
        }
    }

    private void PublishPhraseMatches(
        TranscriptSessionId sessionId,
        LogicalStreamId logicalStreamId,
        string text,
        bool isFinal,
        DateTime occurredAtUtc
    ) {
        var matches = _phraseTriggers.Evaluate(sessionId, logicalStreamId, text, isFinal, occurredAtUtc);
        foreach (var match in matches) {
            var match1 = match;
            Dispatch(observer => observer.OnPhraseMatched(match1));
        }
    }

    private void Dispatch(Action<ITranscriptionObserver> callback) {
        var observers = Volatile.Read(ref _observers);
        foreach (var t in observers) {
            try {
                callback(t);
            } catch (Exception exception) {
                _logger.LogWarning($"A transcription observer threw an exception and was isolated:\n{exception}");
            }
        }
    }
}
