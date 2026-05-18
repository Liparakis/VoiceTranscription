using System;
using BepInEx;
using VoiceTranscription.Api.Services;
using VoiceTranscription.Configuration;
using VoiceTranscription.Harness;
using VoiceTranscription.ModelManagement;
using VoiceTranscription.Pipeline;
using VoiceTranscription.Providers;
using VoiceTranscription.Sessions;
using VoiceTranscription.UI;

namespace VoiceTranscription.Bootstrap;

/// <summary>
/// Plugin entrypoint that wires the transcription pipeline into the SSMP voice-frame event stream.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("io.github.bobbythecatfish.SSMP.VoiceChat")]
public sealed class VoiceTranscriptionPlugin : BaseUnityPlugin {
    /// <summary>
    /// The BepInEx plugin identifier.
    /// </summary>
    private const string PluginGuid = "io.github.liparakis.VoiceTranscription";

    /// <summary>
    /// The human-readable plugin name.
    /// </summary>
    private const string PluginName = "VoiceTranscription";

    /// <summary>
    /// The plugin version.
    /// </summary>
    private const string PluginVersion = "0.1.0";

    private VoiceFrameSubscription? _subscription;
    private TranscriptionWorker? _worker;
    private WorkerTranscriptionProvider? _provider;
    private IDisposable? _harnessSubscription;
    private ITranscriptionControlSurface? _controlSurface;
    private TranscriptionDebugPanel? _debugPanel;

    private void Awake() {
        var configStore = TranscriptionConfigFactory.CreateStore(Config);
        var config = configStore.CreateSnapshot();
        var service = new TranscriptionService(config, Logger);
        var modelManager = new ModelManager(config, Logger);
        var provider = new WorkerTranscriptionProvider(configStore, modelManager, Logger);
        provider.StatusChanged += service.PublishWorkerStatus;
        provider.Initialize();

        var worker = new TranscriptionWorker(config, service, provider, Logger);
        var subscription = new VoiceFrameSubscription(worker, config, service, Logger);

        worker.Start();
        subscription.Start();

        _provider = provider;
        _worker = worker;
        _subscription = subscription;
        VoiceTranscriptionServices.Current = service;
        _controlSurface = new TranscriptionControlSurface(provider, modelManager, configStore);
        if (configStore.EnableConsoleHarness) {
            _harnessSubscription = service.Subscribe(new ConsoleTranscriptionHarness(Logger));
        }

        try {
            _debugPanel = new TranscriptionDebugPanel(_controlSurface, Logger);
        } catch (Exception ex) {
            Logger.LogWarning($"The transcription debug panel failed to initialize and will stay disabled: {ex}");
        }

        service.PublishWorkerStatus(provider.GetStatus());

        Logger.LogInfo(
            provider.CanTranscribe
                ? "Voice transcription initialized."
                : $"Voice transcription initialized without an available provider: {provider.UnavailableReason}"
        );
        if (configStore.EnableConsoleHarness) {
            Logger.LogInfo(
                "Console transcription harness is active. Speak into SSMP voice chat and watch the BepInEx console."
            );
        }
    }

    private void OnDestroy() {
        _harnessSubscription?.Dispose();
        _harnessSubscription = null;

        _subscription?.Dispose();
        _subscription = null;

        _debugPanel?.Dispose();
        _debugPanel = null;

        _controlSurface = null;
        VoiceTranscriptionServices.Current = null;

        _worker?.Dispose();
        _worker = null;

        _provider?.Dispose();
        _provider = null;
    }

    private void Update() {
        _debugPanel?.Update();
    }
}
