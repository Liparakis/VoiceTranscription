using System;
using System.IO;

namespace VoiceTranscription.Worker;

/// <summary>
/// Immutable startup options parsed from the worker command line.
/// </summary>
internal sealed class WorkerOptions
{
    private WorkerOptions(string pipeName, string modelPath, string language, int threadCount)
    {
        PipeName = pipeName;
        ModelPath = modelPath;
        Language = language;
        ThreadCount = threadCount;
    }

    /// <summary>
    /// Gets the named pipe used to communicate with the plugin.
    /// </summary>
    public string PipeName { get; }

    /// <summary>
    /// Gets the local Whisper model path.
    /// </summary>
    public string ModelPath { get; }

    /// <summary>
    /// Gets the configured transcription language.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// Gets the maximum number of threads Whisper may use.
    /// </summary>
    public int ThreadCount { get; }

    /// <summary>
    /// Parses the worker command line into one validated option bag.
    /// </summary>
    public static WorkerOptions Parse(string[] args)
    {
        string? pipeName = null;
        string? modelPath = null;
        string? language = null;
        var threadCount = 2;

        for (var index = 0; index < args.Length; index += 2)
        {
            if (index + 1 >= args.Length)
            {
                throw new ArgumentException("Worker arguments must be supplied as --name value pairs.");
            }

            var optionName = args[index];
            var optionValue = args[index + 1];
            switch (optionName)
            {
                case "--pipe-name":
                    pipeName = optionValue;
                    break;
                case "--model-path":
                    modelPath = optionValue;
                    break;
                case "--language":
                    language = optionValue;
                    break;
                case "--threads":
                    if (!int.TryParse(optionValue, out threadCount) || threadCount <= 0)
                    {
                        throw new ArgumentException("The worker requires a positive integer --threads value.");
                    }

                    break;
                default:
                    throw new ArgumentException($"Unknown worker argument '{optionName}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(pipeName))
        {
            throw new ArgumentException("The worker requires a --pipe-name value.");
        }

        if (string.IsNullOrWhiteSpace(modelPath))
        {
            throw new ArgumentException("The worker requires a --model-path value.");
        }

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException("The configured Whisper model asset does not exist.", modelPath);
        }

        return new WorkerOptions(pipeName, modelPath, string.IsNullOrWhiteSpace(language) ? "en" : language, threadCount);
    }
}
