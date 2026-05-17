using BepInEx;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Configuration;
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

    /// <summary>
    /// Gets the globally accessible transcription service instance.
    /// </summary>
    public static ITranscriptionService? Service { get; private set; }

    private VoiceFrameSubscription? _subscription;
    private TranscriptionWorker? _worker;
    private TranscriptionService? _service;
    private ITranscriptionProvider? _provider;

    private void Awake()
    {
        var config = TranscriptionConfigFactory.Create(Config);
        var service = new TranscriptionService(config, Logger);
        var provider = new WhisperNetTranscriptionProvider(config, Logger);
        provider.Initialize();

        var worker = new TranscriptionWorker(config, service, provider, Logger);
        var subscription = new VoiceFrameSubscription(worker, config, service, Logger);

        worker.Start();
        subscription.Start();

        _provider = provider;
        _worker = worker;
        _subscription = subscription;
        _service = service;
        Service = service;

        Logger.LogInfo(provider.CanTranscribe
            ? "Voice transcription initialized."
            : $"Voice transcription initialized without an available provider: {provider.UnavailableReason}");
    }

    private void OnDestroy()
    {
        Service = null;

        _subscription?.Dispose();
        _subscription = null;

        _worker?.Dispose();
        _worker = null;

        _provider?.Dispose();
        _provider = null;

        _service = null;
    }
}
