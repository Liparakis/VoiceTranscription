namespace VoiceTranscription.Worker;

/// <summary>
/// Selects the preferred backend startup mode inside the worker.
/// </summary>
internal enum WorkerBackendPreference
{
    Cpu = 0,
    Vulkan = 1,
    Auto = 2,
}
