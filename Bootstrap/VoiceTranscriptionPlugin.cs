using System;
using BepInEx;
using VoiceTranscription.Configuration;
using VoiceTranscription.Harness;
using VoiceTranscription.Pipeline;
using VoiceTranscription.Providers;
using VoiceTranscription.Sessions;

namespace VoiceTranscription.Bootstrap;

/// <summary>
/// Plugin entrypoint that wires the transcription pipeline into the SSMP voice-frame event stream.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("io.github.bobbythecatfish.SSMP.VoiceChat")]
public sealed class VoiceTranscriptionPlugin : BaseUnityPlugin
{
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
    private ITranscriptionProvider? _provider;
    private IDisposable? _harnessSubscription;

    private void Awake()
    {
        var config = TranscriptionConfigFactory.Create(Config);
        var service = new TranscriptionService(config, Logger);
        var provider = new WorkerTranscriptionProvider(config, Logger);
        provider.Initialize();

        var worker = new TranscriptionWorker(config, service, provider, Logger);
        var subscription = new VoiceFrameSubscription(worker, config, service, Logger);

        worker.Start();
        subscription.Start();

        _provider = provider;
        _worker = worker;
        _subscription = subscription;
        _harnessSubscription = service.Subscribe(new ConsoleTranscriptionHarness(Logger));

        Logger.LogInfo(provider.CanTranscribe
            ? "Voice transcription initialized."
            : $"Voice transcription initialized without an available provider: {provider.UnavailableReason}");
        Logger.LogInfo("Console transcription harness is active. Speak into SSMP voice chat and watch the BepInEx console.");
    }

    private void OnDestroy()
    {
        _harnessSubscription?.Dispose();
        _harnessSubscription = null;

        _subscription?.Dispose();
        _subscription = null;

        _worker?.Dispose();
        _worker = null;

        _provider?.Dispose();
        _provider = null;
    }
}
