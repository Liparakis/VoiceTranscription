using System;
using BepInEx;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Services;

namespace VoiceTranscription.Examples;

/// <summary>
/// Example plugin that uses the lightweight callback subscriptions.
/// Best for simple mods that only care about one or two event categories.
/// </summary>
[BepInPlugin("example.voice-transcription.callbacks", "VoiceTranscription Callback Example", "0.1.0")]
public sealed class CallbackSubscriptionExamplePlugin : BaseUnityPlugin {
    private IDisposable? _partialSubscription;
    private IDisposable? _finalSubscription;
    private IDisposable? _errorSubscription;

    private void Awake() {
        // The plugin registers the active service instance here instead of resolving it through DI.
        var service = VoiceTranscriptionServices.Current;
        if (service == null) {
            Logger.LogWarning("VoiceTranscription service was not available during Awake.");
            return;
        }

        // Use the narrow callback subscriptions when the mod only needs a few event categories.
        _partialSubscription = service.SubscribePartials(partialEvent => {
            Logger.LogInfo(
                $"Partial text='{partialEvent.TextContext.Text}' " +
                $"stream={partialEvent.Context.LogicalStreamId} " +
                $"source={partialEvent.Context.Source}"
            );
        });

        _finalSubscription = service.SubscribeFinals(finalEvent => {
            Logger.LogInfo(
                $"Final text='{finalEvent.TextContext.Text}' " +
                $"chunk={finalEvent.TextContext.ChunkIndex} " +
                $"streamFinal={finalEvent.IsStreamFinal}"
            );
        });

        _errorSubscription = service.SubscribeErrors(errorEvent => {
            Logger.LogWarning($"Transcription error: {errorEvent.Message}");
        });
    }

    private void OnDestroy() {
        // Always dispose subscriptions so the service stops calling into unloaded plugins.
        _partialSubscription?.Dispose();
        _finalSubscription?.Dispose();
        _errorSubscription?.Dispose();
    }
}
