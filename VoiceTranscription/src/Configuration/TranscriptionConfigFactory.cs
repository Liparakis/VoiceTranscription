using BepInEx.Configuration;
using VoiceTranscription.Api;
using VoiceTranscription.ModelManagement;

namespace VoiceTranscription.Configuration;

/// <summary>
/// Creates immutable configuration snapshots from BepInEx configuration entries.
/// </summary>
internal static class TranscriptionConfigFactory {
    public static TranscriptionConfigStore CreateStore(ConfigFile configFile) => new(configFile);

    /// <summary>
    /// Creates a configuration snapshot for the plugin.
    /// </summary>
    public static TranscriptionConfig Create(ConfigFile configFile) => CreateStore(configFile).CreateSnapshot();
}
