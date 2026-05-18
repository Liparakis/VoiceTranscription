using System;
using System.Collections.Generic;
using System.Threading;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Interfaces;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Transcript;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Triggers.Identifiers;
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
    private ITranscriptObserver[] _observers = [];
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
    public IDisposable Subscribe(ITranscriptObserver observer) {
        if (observer == null) {
            throw new ArgumentNullException(nameof(observer));
        }

        while (true) {
            var current = Volatile.Read(ref _observers);
            var updated = new ITranscriptObserver[current.Length + 1];
            Array.Copy(current, updated, current.Length);
            updated[current.Length] = observer;

            if (Interlocked.CompareExchange(ref _observers, updated, current) == current) {
                return new ObserverSubscription(() => Unsubscribe(observer));
            }
        }
    }

    /// <inheritdoc />
    public IDisposable SubscribeSessionStarted(Action<TranscriptSessionStartedEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onSessionStarted: callback));

    /// <inheritdoc />
    public IDisposable SubscribePartials(Action<TranscriptPartialEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onPartialResult: callback));

    /// <inheritdoc />
    public IDisposable SubscribeFinals(Action<TranscriptFinalEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onFinalResult: callback));

    /// <inheritdoc />
    public IDisposable SubscribeSessionEnded(Action<TranscriptSessionEndedEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onSessionEnded: callback));

    /// <inheritdoc />
    public IDisposable SubscribePhraseMatches(Action<PhraseMatchedEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onPhraseMatched: callback));

    /// <inheritdoc />
    public IDisposable SubscribeErrors(Action<TranscriptionErrorEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onEngineError: callback));

    /// <inheritdoc />
    public IDisposable SubscribeWorkerStatus(Action<WorkerStatusChangedEvent> callback) =>
        Subscribe(new CallbackTranscriptObserver(onWorkerStatusChanged: callback));

    /// <inheritdoc />
    public PhraseTriggerHandle RegisterPhraseTrigger(PhraseTriggerDefinition definition) =>
        _phraseTriggers.Register(definition);

    /// <inheritdoc />
    public IDisposable RegisterPhraseTrigger(PhraseTriggerDefinition definition, Action<PhraseMatchedEvent> callback) =>
        _phraseTriggers.Register(definition, callback);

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
            eventArgs,
            eventArgs.TextContext.Text,
            eventArgs.TextContext.NormalizedText,
            eventArgs.TextContext.ChunkIndex,
            isFinal: eventArgs.TextContext.IsFinal
        );
    }

    /// <summary>
    /// Publishes a final transcript update and associated phrase matches.
    /// </summary>
    public void PublishFinal(TranscriptFinalEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, snapshot);
        Dispatch(observer => observer.OnFinalResult(eventArgs));
        PublishPhraseMatches(
            eventArgs,
            eventArgs.TextContext.Text,
            eventArgs.TextContext.NormalizedText,
            eventArgs.TextContext.ChunkIndex,
            isFinal: eventArgs.TextContext.IsFinal
        );
    }

    /// <summary>
    /// Publishes a session-ended event and stores eligible history.
    /// </summary>
    public void PublishSessionEnded(TranscriptSessionEndedEvent eventArgs, TranscriptSessionSnapshot snapshot) {
        Volatile.Write(ref _activeSession, null);
        if (!snapshot.Context.WasDiscarded) {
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

    private void Unsubscribe(ITranscriptObserver observer) {
        while (true) {
            var current = Volatile.Read(ref _observers);
            var index = Array.IndexOf(current, observer);
            if (index < 0) {
                return;
            }

            var updated = new ITranscriptObserver[current.Length - 1];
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
        TranscriptSessionEvent eventArgs,
        string text,
        string normalizedText,
        int chunkIndex,
        bool isFinal
    ) {
        var matches = _phraseTriggers.Evaluate(
            eventArgs.Context,
            text,
            normalizedText,
            chunkIndex,
            isFinal
        );
        foreach (var match in matches) {
            var match1 = match;
            Dispatch(observer => observer.OnPhraseMatched(match1));
        }
    }

    private void Dispatch(Action<ITranscriptObserver> callback) {
        var observers = Volatile.Read(ref _observers);
        foreach (var t in observers) {
            try {
                callback(t);
            } catch (Exception exception) {
                _logger.LogWarning($"A transcription observer threw an exception and was isolated:\n{exception}");
            }
        }
    }

    private sealed class CallbackTranscriptObserver : ITranscriptObserver {
        private readonly Action<TranscriptSessionStartedEvent>? _onSessionStarted;
        private readonly Action<TranscriptPartialEvent>? _onPartialResult;
        private readonly Action<TranscriptFinalEvent>? _onFinalResult;
        private readonly Action<TranscriptSessionEndedEvent>? _onSessionEnded;
        private readonly Action<PhraseMatchedEvent>? _onPhraseMatched;
        private readonly Action<TranscriptionErrorEvent>? _onEngineError;
        private readonly Action<WorkerStatusChangedEvent>? _onWorkerStatusChanged;

        public CallbackTranscriptObserver(
            Action<TranscriptSessionStartedEvent>? onSessionStarted = null,
            Action<TranscriptPartialEvent>? onPartialResult = null,
            Action<TranscriptFinalEvent>? onFinalResult = null,
            Action<TranscriptSessionEndedEvent>? onSessionEnded = null,
            Action<PhraseMatchedEvent>? onPhraseMatched = null,
            Action<TranscriptionErrorEvent>? onEngineError = null,
            Action<WorkerStatusChangedEvent>? onWorkerStatusChanged = null
        ) {
            _onSessionStarted = onSessionStarted;
            _onPartialResult = onPartialResult;
            _onFinalResult = onFinalResult;
            _onSessionEnded = onSessionEnded;
            _onPhraseMatched = onPhraseMatched;
            _onEngineError = onEngineError;
            _onWorkerStatusChanged = onWorkerStatusChanged;
        }

        public void OnSessionStarted(TranscriptSessionStartedEvent eventArgs) => _onSessionStarted?.Invoke(eventArgs);

        public void OnPartialResult(TranscriptPartialEvent eventArgs) => _onPartialResult?.Invoke(eventArgs);

        public void OnFinalResult(TranscriptFinalEvent eventArgs) => _onFinalResult?.Invoke(eventArgs);

        public void OnSessionEnded(TranscriptSessionEndedEvent eventArgs) => _onSessionEnded?.Invoke(eventArgs);

        public void OnPhraseMatched(PhraseMatchedEvent eventArgs) => _onPhraseMatched?.Invoke(eventArgs);

        public void OnEngineError(TranscriptionErrorEvent eventArgs) => _onEngineError?.Invoke(eventArgs);

        public void OnWorkerStatusChanged(WorkerStatusChangedEvent eventArgs) =>
            _onWorkerStatusChanged?.Invoke(eventArgs);
    }
}
