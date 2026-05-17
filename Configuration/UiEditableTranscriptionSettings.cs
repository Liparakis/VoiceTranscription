namespace VoiceTranscription.Configuration;

/// <summary>
/// Mutable UI-facing settings snapshot that can be edited and written back to the BepInEx config file.
/// </summary>
internal sealed class UiEditableTranscriptionSettings
{
    public bool Enabled { get; set; }

    public bool EnablePartialResults { get; set; }

    public string Language { get; set; } = "en-US";

    public bool FallbackToCpu { get; set; }

    public bool WorkerAutoRestart { get; set; }

    public bool KeepDownloadedModels { get; set; }

    public bool DeleteOldModelOnSwitch { get; set; }

    public int WorkerThreadCount { get; set; }

    public int WorkerStartupTimeoutMs { get; set; }

    public int WorkerRequestTimeoutMs { get; set; }

    public int SilenceFinalizeMs { get; set; }
}
