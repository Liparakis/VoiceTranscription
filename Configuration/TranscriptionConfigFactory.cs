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
        var language = configFile.Bind("General", "Language", "en-US", "The language tag used by the local provider.");
        var modelPath = configFile.Bind("Whisper", "ModelPath", "Models\\ggml-tiny.bin", "Path to the local Whisper GGML model asset relative to the plugin folder or as an absolute path.");
        var silenceFinalizeMs = configFile.Bind("Segmentation", "SilenceFinalizeMs", 600, "Trailing silence required to finalize a session.");
        var maxUtteranceMs = configFile.Bind("Segmentation", "MaxUtteranceMs", 15000, "Maximum utterance duration before forced finalization.");
        var partialEmitIntervalMs = configFile.Bind("Segmentation", "PartialEmitIntervalMs", 250, "Minimum interval between partial transcript attempts.");
        var maxHistorySessions = configFile.Bind("History", "MaxHistorySessions", 50, "Maximum number of completed sessions retained in memory.");
        var minSpeechFrames = configFile.Bind("Segmentation", "MinSpeechFramesBeforeSession", 2, "Speech frames required before a session becomes visible to consumers.");
        var maxQueuedFrames = configFile.Bind("Queue", "MaxQueuedFrames", 256, "Maximum queued frames before new frames are dropped.");

        return new TranscriptionConfig(
            enabled.Value,
            language.Value,
            modelPath.Value,
            silenceFinalizeMs.Value,
            maxUtteranceMs.Value,
            partialEmitIntervalMs.Value,
            maxHistorySessions.Value,
            minSpeechFrames.Value,
            maxQueuedFrames.Value);
    }
}
