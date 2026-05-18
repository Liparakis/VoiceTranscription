using System;
using BepInEx;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Interfaces;
using VoiceTranscription.Api.Services;

namespace VoiceTranscription.Examples;

#pragma warning disable CS1591

/// <summary>
/// Example plugin that uses the full observer interface.
/// Best for advanced consumers that want one object to receive the whole event surface.
/// </summary>
[BepInPlugin("example.voice-transcription.observer", "VoiceTranscription Observer Example", "0.1.0")]
public sealed class FullObserverExamplePlugin : BaseUnityPlugin, ITranscriptObserver {
    private IDisposable? _observerSubscription;

    private void Awake() {
        // The observer API is the high-control path for consumers that want the full event surface.
        var service = VoiceTranscriptionServices.Current;
        if (service == null) {
            Logger.LogWarning("VoiceTranscription service was not available during Awake.");
            return;
        }

        _observerSubscription = service.Subscribe(this);
    }

    private void OnDestroy() {
        // Unsubscribe on unload to avoid dangling callbacks into this plugin instance.
        _observerSubscription?.Dispose();
    }

    public void OnSessionStarted(TranscriptSessionStartedEvent eventArgs) {
        Logger.LogInfo(
            $"Started stream={eventArgs.Context.LogicalStreamId} " +
            $"source={eventArgs.Context.Source} " +
            $"speaker={eventArgs.Context.SourceContext.SpeakerId ?? "n/a"} " +
            $"language={eventArgs.Language}"
        );
    }

    public void OnPartialResult(TranscriptPartialEvent eventArgs) {
        Logger.LogInfo($"Partial #{eventArgs.TextContext.Sequence}: {eventArgs.TextContext.Text}");
    }

    public void OnFinalResult(TranscriptFinalEvent eventArgs) {
        Logger.LogInfo(
            $"Final #{eventArgs.TextContext.Sequence}: {eventArgs.TextContext.Text} " +
            $"chunkFinal={eventArgs.IsChunkFinal} streamFinal={eventArgs.IsStreamFinal}"
        );
    }

    public void OnSessionEnded(TranscriptSessionEndedEvent eventArgs) {
        Logger.LogInfo($"Ended finalText='{eventArgs.FinalText}' discarded={eventArgs.WasDiscarded}");
    }

    public void OnPhraseMatched(PhraseMatchedEvent eventArgs) {
        Logger.LogInfo(
            $"Observed route trigger={eventArgs.TriggerId} " +
            $"matched='{eventArgs.MatchedPhrase}' " +
            $"score={eventArgs.ScorePercent}"
        );
    }

    public void OnEngineError(TranscriptionErrorEvent eventArgs) {
        Logger.LogWarning($"Engine error: {eventArgs.Message}");
    }

    public void OnWorkerStatusChanged(WorkerStatusChangedEvent eventArgs) {
        Logger.LogInfo($"Worker status: {eventArgs.Snapshot.State}");
    }
}

#pragma warning restore CS1591
