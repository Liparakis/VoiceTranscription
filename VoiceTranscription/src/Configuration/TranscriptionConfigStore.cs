using BepInEx.Configuration;
using VoiceTranscription.Api.Config;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.ModelManagement;

namespace VoiceTranscription.Configuration;

/// <summary>
/// Owns the bound BepInEx config entries and can produce immutable runtime snapshots on demand.
/// </summary>
internal sealed class TranscriptionConfigStore {
    private const string LegacyWorkerExecutablePath = "Worker\\VoiceTranscription.Worker.exe";
    private const string NativeWorkerExecutablePath = "Worker\\VoiceTranscription.NativeWorker.exe";

    private readonly ConfigFile _configFile;
    private readonly ConfigEntry<bool> _enabled;
    private readonly ConfigEntry<bool> _enableConsoleHarness;
    private readonly ConfigEntry<bool> _enableSchedulingDiagnostics;
    private readonly ConfigEntry<bool> _enablePartialResults;
    private readonly ConfigEntry<string> _language;
    private readonly ConfigEntry<TranscriptionModelPreset> _modelPreset;
    private readonly ConfigEntry<string> _modelPath;
    private readonly ConfigEntry<string> _workerExecutablePath;
    private readonly ConfigEntry<TranscriptionBackend> _backend;
    private readonly ConfigEntry<bool> _fallbackToCpu;
    private readonly ConfigEntry<bool> _workerAutoRestart;
    private readonly ConfigEntry<int> _workerThreadCount;
    private readonly ConfigEntry<int> _workerStartupTimeoutMs;
    private readonly ConfigEntry<int> _workerRequestTimeoutMs;
    private readonly ConfigEntry<int> _silenceFinalizeMs;
    private readonly ConfigEntry<int> _maxUtteranceMs;
    private readonly ConfigEntry<int> _partialMinAudioMs;
    private readonly ConfigEntry<int> _partialWindowMs;
    private readonly ConfigEntry<int> _partialEmitIntervalMs;
    private readonly ConfigEntry<int> _maxHistorySessions;
    private readonly ConfigEntry<int> _minSpeechFrames;
    private readonly ConfigEntry<int> _maxQueuedFrames;

    public TranscriptionConfigStore(ConfigFile configFile) {
        _configFile = configFile;
        _enabled = configFile.Bind("General", "Enabled", true, "Whether local microphone transcription is enabled.");
        _enableConsoleHarness = configFile.Bind(
            "Debug", "EnableConsoleHarness", false,
            "Whether the built-in console transcription harness is active. This logs all transcription activities to the BepInEx console."
        );
        _enableSchedulingDiagnostics = configFile.Bind(
            "Debug", "EnableSchedulingDiagnostics", false,
            "Whether to log detailed scheduling diagnostics in the background worker."
        );
        _enablePartialResults = configFile.Bind(
            "General", "EnablePartialResults", true,
            "Whether to attempt partial transcript updates during an active utterance. Partials now use a bounded rolling window to keep CPU and latency under better control than full-utterance retries."
        );
        _language = configFile.Bind("General", "Language", "en-US", "The language tag used by the local provider.");
        _modelPreset = configFile.Bind(
            "Whisper", "ModelPreset", TranscriptionModelPreset.Base,
            "Known model preset to use when resolving the active transcription model."
        );
        _modelPath = configFile.Bind(
            "Whisper", "ModelPath", "Models\\ggml-base.bin",
            "Path to the local Whisper GGML model asset relative to the plugin folder or as an absolute path. This remains supported for custom models and backward compatibility."
        );
        _workerExecutablePath = configFile.Bind(
            "Worker", "ExecutablePath", NativeWorkerExecutablePath,
            "Path to the external transcription worker executable relative to the plugin folder or as an absolute path."
        );
        if (string.Equals(
                _workerExecutablePath.Value, LegacyWorkerExecutablePath, System.StringComparison.OrdinalIgnoreCase
            )) {
            _workerExecutablePath.Value = NativeWorkerExecutablePath;
            _configFile.Save();
        }

        _backend = configFile.Bind(
            "Worker", "Backend", TranscriptionBackend.Cpu,
            "Preferred worker backend. Auto prefers Vulkan and falls back to CPU."
        );
        _fallbackToCpu = configFile.Bind(
            "Worker", "FallbackToCpu", true,
            "Whether the worker should fall back to CPU when the preferred backend fails."
        );
        _workerAutoRestart = configFile.Bind(
            "Worker", "AutoRestart", true, "Whether the mod may attempt bounded worker auto-restart after failure."
        );
        _workerThreadCount = configFile.Bind(
            "Worker", "ThreadCount", 2,
            "Maximum number of Whisper worker threads. Lower values reduce CPU spikes but can increase inference time."
        );
        _workerStartupTimeoutMs = configFile.Bind(
            "Worker", "StartupTimeoutMs", 10000,
            "Maximum time to wait for the external transcription worker to accept its initial pipe connection."
        );
        _workerRequestTimeoutMs = configFile.Bind(
            "Worker", "RequestTimeoutMs", 3000,
            "Maximum time to wait for one worker transcription request before the request is treated as failed."
        );
        _silenceFinalizeMs = configFile.Bind(
            "Segmentation", "SilenceFinalizeMs", 350,
            "Trailing silence required to finalize a session. Lower values reduce end-of-utterance latency but can split phrases more aggressively."
        );
        _maxUtteranceMs = configFile.Bind(
            "Segmentation", "MaxUtteranceMs", 15000, "Maximum utterance duration before forced finalization."
        );
        _partialMinAudioMs = configFile.Bind(
            "Segmentation", "PartialMinAudioMs", 500,
            "Minimum buffered speech duration before attempting a partial transcript."
        );
        _partialWindowMs = configFile.Bind(
            "Segmentation", "PartialWindowMs", 1200,
            "Rolling audio window used for partial inference. Smaller windows reduce CPU and latency but may lose context."
        );
        _partialEmitIntervalMs = configFile.Bind(
            "Segmentation", "PartialEmitIntervalMs", 800,
            "Minimum interval between partial transcript attempts when partials are enabled."
        );
        _maxHistorySessions = configFile.Bind(
            "History", "MaxHistorySessions", 50, "Maximum number of completed sessions retained in memory."
        );
        _minSpeechFrames = configFile.Bind(
            "Segmentation", "MinSpeechFramesBeforeSession", 4,
            "Speech frames required before a session becomes visible to consumers. The default is intentionally above a single VAD blip to reduce noise-only sessions."
        );
        _maxQueuedFrames = configFile.Bind(
            "Queue", "MaxQueuedFrames", 1024, "Maximum queued frames before new frames are dropped."
        );
    }

    public bool EnableConsoleHarness => _enableConsoleHarness.Value;

    public TranscriptionConfig CreateSnapshot() {
        var effectivePreset = ResolveEffectivePreset(_modelPreset.Value, _modelPath.Value);
        return new TranscriptionConfig(
            _enabled.Value,
            _enablePartialResults.Value,
            _language.Value,
            effectivePreset,
            _modelPath.Value,
            ResolveEffectiveWorkerExecutablePath(_workerExecutablePath.Value),
            _backend.Value,
            _fallbackToCpu.Value,
            _workerAutoRestart.Value,
            _workerThreadCount.Value,
            _workerStartupTimeoutMs.Value,
            _workerRequestTimeoutMs.Value,
            _silenceFinalizeMs.Value,
            _maxUtteranceMs.Value,
            _partialMinAudioMs.Value,
            _partialWindowMs.Value,
            _partialEmitIntervalMs.Value,
            _maxHistorySessions.Value,
            _minSpeechFrames.Value,
            _maxQueuedFrames.Value,
            _enableSchedulingDiagnostics.Value
        );
    }

    public UiEditableTranscriptionSettings GetUiEditableSettings() {
        return new UiEditableTranscriptionSettings {
            Enabled = _enabled.Value,
            EnableConsoleHarness = _enableConsoleHarness.Value,
            EnableSchedulingDiagnostics = _enableSchedulingDiagnostics.Value,
            EnablePartialResults = _enablePartialResults.Value,
            Language = _language.Value,
            FallbackToCpu = _fallbackToCpu.Value,
            WorkerAutoRestart = _workerAutoRestart.Value,
            WorkerThreadCount = _workerThreadCount.Value,
            WorkerStartupTimeoutMs = _workerStartupTimeoutMs.Value,
            WorkerRequestTimeoutMs = _workerRequestTimeoutMs.Value,
            SilenceFinalizeMs = _silenceFinalizeMs.Value,
            WorkerExecutablePath = _workerExecutablePath.Value,
            MaxUtteranceMs = _maxUtteranceMs.Value,
            PartialMinAudioMs = _partialMinAudioMs.Value,
            PartialWindowMs = _partialWindowMs.Value,
            PartialEmitIntervalMs = _partialEmitIntervalMs.Value,
            MaxHistorySessions = _maxHistorySessions.Value,
            MinSpeechFramesBeforeSession = _minSpeechFrames.Value,
            MaxQueuedFrames = _maxQueuedFrames.Value,
        };
    }

    public void SaveUiEditableSettings(UiEditableTranscriptionSettings settings) {
        _enabled.Value = settings.Enabled;
        _enableConsoleHarness.Value = settings.EnableConsoleHarness;
        _enableSchedulingDiagnostics.Value = settings.EnableSchedulingDiagnostics;
        _enablePartialResults.Value = settings.EnablePartialResults;
        _language.Value = string.IsNullOrWhiteSpace(settings.Language) ? "en-US" : settings.Language.Trim();
        _fallbackToCpu.Value = settings.FallbackToCpu;
        _workerAutoRestart.Value = settings.WorkerAutoRestart;
        _workerThreadCount.Value = Clamp(settings.WorkerThreadCount, 1, 16);
        _workerStartupTimeoutMs.Value = Clamp(settings.WorkerStartupTimeoutMs, 1000, 60000);
        _workerRequestTimeoutMs.Value = Clamp(settings.WorkerRequestTimeoutMs, 500, 60000);
        _silenceFinalizeMs.Value = Clamp(settings.SilenceFinalizeMs, 100, 5000);
        _workerExecutablePath.Value = string.IsNullOrWhiteSpace(settings.WorkerExecutablePath) ? NativeWorkerExecutablePath : settings.WorkerExecutablePath.Trim();
        _maxUtteranceMs.Value = Clamp(settings.MaxUtteranceMs, 1000, 120000);
        _partialMinAudioMs.Value = Clamp(settings.PartialMinAudioMs, 100, 10000);
        _partialWindowMs.Value = Clamp(settings.PartialWindowMs, 200, 30000);
        _partialEmitIntervalMs.Value = Clamp(settings.PartialEmitIntervalMs, 100, 10000);
        _maxHistorySessions.Value = Clamp(settings.MaxHistorySessions, 5, 500);
        _minSpeechFrames.Value = Clamp(settings.MinSpeechFramesBeforeSession, 1, 100);
        _maxQueuedFrames.Value = Clamp(settings.MaxQueuedFrames, 64, 32768);
        _configFile.Save();
    }

    public void SaveWorkerSelection(TranscriptionModelPreset preset, string modelPath, TranscriptionBackend backend) {
        _modelPreset.Value = preset;
        _modelPath.Value = modelPath;
        _backend.Value = backend;
        _configFile.Save();
    }

    private static int Clamp(int value, int min, int max) {
        if (value < min) {
            return min;
        }

        return value > max ? max : value;
    }

    private static string ResolveEffectiveWorkerExecutablePath(string configuredWorkerExecutablePath) {
        return string.Equals(
            configuredWorkerExecutablePath, LegacyWorkerExecutablePath, System.StringComparison.OrdinalIgnoreCase
        )
            ? NativeWorkerExecutablePath
            : configuredWorkerExecutablePath;
    }

    private static TranscriptionModelPreset ResolveEffectivePreset(
        TranscriptionModelPreset configuredPreset,
        string configuredModelPath
    ) {
        if (configuredPreset == TranscriptionModelPreset.Custom) {
            return configuredPreset;
        }

        var fileName = System.IO.Path.GetFileName(configuredModelPath);
        if (string.IsNullOrWhiteSpace(fileName)) {
            return configuredPreset;
        }

        var inferredPreset = ModelCatalog.InferPreset(fileName);
        if (inferredPreset == TranscriptionModelPreset.Custom) {
            return configuredPreset == TranscriptionModelPreset.Base &&
                   !string.Equals(
                       configuredModelPath, "Models\\ggml-base.bin", System.StringComparison.OrdinalIgnoreCase
                   )
                ? TranscriptionModelPreset.Custom
                : configuredPreset;
        }

        return inferredPreset;
    }
}
