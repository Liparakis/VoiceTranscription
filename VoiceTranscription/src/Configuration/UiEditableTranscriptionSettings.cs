namespace VoiceTranscription.Configuration;

/// <summary>
/// Mutable UI-facing settings snapshot that can be edited and written back to the BepInEx config file.
/// </summary>
internal sealed class UiEditableTranscriptionSettings {
    public bool Enabled { get; set; }

    public bool EnableConsoleHarness { get; set; }

    public bool EnableSchedulingDiagnostics { get; set; }

    public bool EnablePartialResults { get; set; }

    public string Language { get; set; } = "en-US";

    public bool FallbackToCpu { get; set; }

    public bool WorkerAutoRestart { get; set; }

    public int WorkerThreadCount { get; set; }

    public int WorkerStartupTimeoutMs { get; set; }

    public int WorkerRequestTimeoutMs { get; set; }

    public int SilenceFinalizeMs { get; set; }

    public string WorkerExecutablePath { get; set; } = string.Empty;

    public int MaxUtteranceMs { get; set; }

    public int PartialMinAudioMs { get; set; }

    public int PartialWindowMs { get; set; }

    public int PartialEmitIntervalMs { get; set; }

    public int MaxHistorySessions { get; set; }

    public int MinSpeechFramesBeforeSession { get; set; }

    public int MaxQueuedFrames { get; set; }
}
