using System;

namespace VoiceTranscription.Worker;

/// <summary>
/// Resolves the requested backend into one worker-side transcription backend implementation.
/// </summary>
internal static class WorkerRuntimeBootstrap
{
    /// <summary>
    /// Creates one backend transcriber for the current worker process.
    /// </summary>
    public static IWorkerBackendTranscriber Create(WorkerOptions options, out string? startupWarning)
    {
        startupWarning = null;

        switch (options.BackEndPreference)
        {
            case WorkerBackendPreference.Cpu:
                return new WhisperTranscriber(options.ModelPath, options.Language, options.ThreadCount);
            case WorkerBackendPreference.Vulkan:
                return CreateCpuFallbackOrThrow(options, ref startupWarning);
            case WorkerBackendPreference.Auto:
                return CreateCpuFallbackOrThrow(options, ref startupWarning);

            default:
                return new WhisperTranscriber(options.ModelPath, options.Language, options.ThreadCount);
        }
    }

    private static IWorkerBackendTranscriber CreateCpuFallbackOrThrow(WorkerOptions options, ref string? startupWarning)
    {
        var exception = new NotSupportedException("The Vulkan backend is not implemented yet in this worker.");
        if (!options.FallbackToCpu)
        {
            throw exception;
        }

        startupWarning = $"Requested Vulkan backend failed and the worker fell back to CPU: {exception.Message}";
        return new WhisperTranscriber(options.ModelPath, options.Language, options.ThreadCount);
    }
}
