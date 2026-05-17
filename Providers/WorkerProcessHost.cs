using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;
using VoiceTranscription.Api;

namespace VoiceTranscription.Providers;

/// <summary>
/// Starts and owns the external transcription worker process for the lifetime of the plugin provider.
/// </summary>
internal sealed class WorkerProcessHost : IDisposable
{
    private readonly Process _process;
    private readonly StringBuilder _stdout = new();
    private readonly StringBuilder _stderr = new();
    private readonly object _sync = new();

    private WorkerProcessHost(Process process)
    {
        _process = process;
        _process.OutputDataReceived += OnOutputDataReceived;
        _process.ErrorDataReceived += OnErrorDataReceived;
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    /// <summary>
    /// Starts one worker process configured for a single named-pipe endpoint.
    /// </summary>
    public static WorkerProcessHost Start(
        string workerExecutablePath,
        string pipeName,
        string modelPath,
        string language,
        TranscriptionBackend backend,
        bool fallbackToCpu,
        int workerThreadCount,
        ManualLogSource logger)
    {
        var resolvedPath = ResolvePath(workerExecutablePath);
        if (!File.Exists(resolvedPath))
        {
            throw new FileNotFoundException("The transcription worker executable was not found.", resolvedPath);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = resolvedPath,
            Arguments = BuildArguments(pipeName, modelPath, language, backend, fallbackToCpu, workerThreadCount),
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(resolvedPath) ?? AppDomain.CurrentDomain.BaseDirectory,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("The transcription worker process could not be started.");
        logger.LogInfo($"Starting transcription worker at '{resolvedPath}'.");
        return new WorkerProcessHost(process);
    }

    /// <summary>
    /// Gets a short diagnostic string describing the current worker state.
    /// </summary>
    public string GetDiagnosticSummary()
    {
        var builder = new StringBuilder();
        if (_process.HasExited)
        {
            builder.Append($"Worker exited with code {_process.ExitCode}.");
        }
        else
        {
            builder.Append("Worker is running.");
        }

        var stdout = ReadAndTrim(_stdout);
        if (!string.IsNullOrEmpty(stdout))
        {
            builder.Append(" stdout: ");
            builder.Append(stdout);
        }

        var stderr = ReadAndTrim(_stderr);
        if (!string.IsNullOrEmpty(stderr))
        {
            builder.Append(" stderr: ");
            builder.Append(stderr);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Gets the worker process id.
    /// </summary>
    public int ProcessId => _process.Id;

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill();
                _process.WaitForExit(2000);
            }
        }
        catch
        {
            // The plugin must not fail shutdown because the child process is already gone or inaccessible.
        }
        finally
        {
            _process.OutputDataReceived -= OnOutputDataReceived;
            _process.ErrorDataReceived -= OnErrorDataReceived;
            _process.Dispose();
        }
    }

    private void OnOutputDataReceived(object sender, DataReceivedEventArgs eventArgs)
    {
        AppendLine(_stdout, eventArgs.Data);
    }

    private void OnErrorDataReceived(object sender, DataReceivedEventArgs eventArgs)
    {
        AppendLine(_stderr, eventArgs.Data);
    }

    private void AppendLine(StringBuilder builder, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        lock (_sync)
        {
            if (builder.Length > 0)
            {
                builder.Append(" | ");
            }

            builder.Append(value.Trim());
        }
    }

    private string ReadAndTrim(StringBuilder builder)
    {
        lock (_sync)
        {
            return builder.ToString();
        }
    }

    private static string ResolvePath(string configuredPath)
    {
        if (Path.IsPathRooted(configuredPath))
        {
            return configuredPath;
        }

        var assemblyDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ??
                                AppDomain.CurrentDomain.BaseDirectory;
        return Path.GetFullPath(Path.Combine(assemblyDirectory, configuredPath));
    }

    private static string BuildArguments(
        string pipeName,
        string modelPath,
        string language,
        TranscriptionBackend backend,
        bool fallbackToCpu,
        int workerThreadCount)
    {
        return $"--pipe-name {Quote(pipeName)} --model-path {Quote(modelPath)} --language {Quote(language)} --backend {Quote(backend.ToString())} --fallback-to-cpu {fallbackToCpu.ToString().ToLowerInvariant()} --threads {workerThreadCount}";
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }
}
