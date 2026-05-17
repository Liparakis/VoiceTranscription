using BepInEx.Configuration;
using VoiceTranscription.Api;

namespace VoiceTranscription.Configuration;

/// <summary>
/// Creates immutable configuration snapshots from BepInEx configuration entries.
/// </summary>
internal static class TranscriptionConfigFactory
{
    /// <summary>
    /// Creates a configuration snapshot for the plugin.
    /// </summary>
    public static TranscriptionConfig Create(ConfigFile configFile)
    {
        var enabled = configFile.Bind("General", "Enabled", true, "Whether local microphone transcription is enabled.");
        var enablePartialResults = configFile.Bind("General", "EnablePartialResults", false, "Whether to attempt partial transcript updates during an active utterance. This is disabled by default because re-running Whisper on every short interval is expensive and can cause frame drops.");
        var language = configFile.Bind("General", "Language", "en-US", "The language tag used by the local provider.");
        var modelPath = configFile.Bind("Whisper", "ModelPath", "Models\\ggml-tiny.bin", "Path to the local Whisper GGML model asset relative to the plugin folder or as an absolute path.");
        var workerExecutablePath = configFile.Bind("Worker", "ExecutablePath", "Worker\\VoiceTranscription.Worker.exe", "Path to the external transcription worker executable relative to the plugin folder or as an absolute path.");
        var workerThreadCount = configFile.Bind("Worker", "ThreadCount", 2, "Maximum number of Whisper worker threads. Lower values reduce CPU spikes but can increase inference time.");
        var workerStartupTimeoutMs = configFile.Bind("Worker", "StartupTimeoutMs", 10000, "Maximum time to wait for the external transcription worker to accept its initial pipe connection.");
        var silenceFinalizeMs = configFile.Bind("Segmentation", "SilenceFinalizeMs", 350, "Trailing silence required to finalize a session. Lower values reduce end-of-utterance latency but can split phrases more aggressively.");
        var maxUtteranceMs = configFile.Bind("Segmentation", "MaxUtteranceMs", 15000, "Maximum utterance duration before forced finalization.");
        var partialEmitIntervalMs = configFile.Bind("Segmentation", "PartialEmitIntervalMs", 1500, "Minimum interval between partial transcript attempts when partials are enabled.");
        var maxHistorySessions = configFile.Bind("History", "MaxHistorySessions", 50, "Maximum number of completed sessions retained in memory.");
        var minSpeechFrames = configFile.Bind("Segmentation", "MinSpeechFramesBeforeSession", 4, "Speech frames required before a session becomes visible to consumers. The default is intentionally above a single VAD blip to reduce noise-only sessions.");
        var maxQueuedFrames = configFile.Bind("Queue", "MaxQueuedFrames", 1024, "Maximum queued frames before new frames are dropped.");

        return new TranscriptionConfig(
            enabled.Value,
            enablePartialResults.Value,
            language.Value,
            modelPath.Value,
            workerExecutablePath.Value,
            workerThreadCount.Value,
            workerStartupTimeoutMs.Value,
            silenceFinalizeMs.Value,
            maxUtteranceMs.Value,
            partialEmitIntervalMs.Value,
            maxHistorySessions.Value,
            minSpeechFrames.Value,
            maxQueuedFrames.Value);
    }
}
