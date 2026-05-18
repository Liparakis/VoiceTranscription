using VoiceTranscription.Sessions.Interfaces;

// ReSharper disable UnusedMember.Global
namespace VoiceTranscription.Api.Services;

/// <summary>
/// Provides the current public transcription service instance for downstream mods.
/// </summary>
public static class VoiceTranscriptionServices {
    /// <summary>
    /// Gets the currently registered transcription service, if available.
    /// </summary>
    public static ITranscriptionService? Current { get; internal set; }

    /// <summary>
    /// Attempts to get the currently registered transcription service.
    /// </summary>
    public static bool TryGetCurrent(out ITranscriptionService? service) {
        service = Current;
        return service != null;
    }
}
