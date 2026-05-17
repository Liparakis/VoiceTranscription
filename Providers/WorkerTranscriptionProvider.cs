using System;
using System.Buffers;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Shared.Protocol;

namespace VoiceTranscription.Providers;

/// <summary>
/// External-process provider that forwards PCM payloads to a separate worker over one named pipe.
/// </summary>
internal sealed class WorkerTranscriptionProvider : ITranscriptionProvider
{
    private readonly TranscriptionConfig _config;
    private readonly ManualLogSource _logger;
    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private WorkerProcessHost? _workerProcess;
    private NamedPipeClientStream? _pipe;
    private BinaryReader? _reader;
    private BinaryWriter? _writer;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerTranscriptionProvider"/> class.
    /// </summary>
    public WorkerTranscriptionProvider(TranscriptionConfig config, ManualLogSource logger)
    {
        _config = config;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool CanTranscribe { get; private set; }

    /// <inheritdoc />
    public string? UnavailableReason { get; private set; }

    /// <inheritdoc />
    public void Initialize()
    {
        var resolvedModelPath = ResolvePath(_config.ModelPath);
        if (!File.Exists(resolvedModelPath))
        {
            UnavailableReason = $"Whisper model asset was not found at '{resolvedModelPath}'.";
            return;
        }

        var pipeName = "VoiceTranscription-" + Guid.NewGuid().ToString("N");
        try
        {
            _workerProcess = WorkerProcessHost.Start(_config.WorkerExecutablePath, pipeName, resolvedModelPath, _config.Language, _config.WorkerThreadCount, _logger);
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None);
            pipe.Connect(_config.WorkerStartupTimeoutMs);

            _pipe = pipe;
            _reader = new BinaryReader(pipe);
            _writer = new BinaryWriter(pipe);

            var response = SendRequest(WorkerRequestKind.Ping, ReadOnlyMemory<byte>.Empty, 0, 0, CancellationToken.None);
            CanTranscribe = response.status == WorkerResponseStatus.Ok;
            UnavailableReason = CanTranscribe ? null : response.message;
        }
        catch (Exception exception)
        {
            CanTranscribe = false;
            var diagnostic = _workerProcess?.GetDiagnosticSummary();
            UnavailableReason = string.IsNullOrWhiteSpace(diagnostic)
                ? exception.Message
                : $"{exception.Message} {diagnostic}";
            _logger.LogWarning($"Failed to initialize the external transcription worker:\n{exception}");
            if (!string.IsNullOrWhiteSpace(diagnostic))
            {
                _logger.LogWarning($"Worker diagnostic: {diagnostic}");
            }
            DisposeWorkerResources();
        }
    }

    /// <inheritdoc />
    public ValueTask<string?> TranscribePartialAsync(ReadOnlyMemory<byte> pcm16Data, int sampleRate, byte channels, CancellationToken cancellationToken)
        => new(Transcribe(WorkerRequestKind.Partial, pcm16Data, sampleRate, channels, cancellationToken));

    /// <inheritdoc />
    public ValueTask<string?> TranscribeFinalAsync(ReadOnlyMemory<byte> pcm16Data, int sampleRate, byte channels, CancellationToken cancellationToken)
        => new(Transcribe(WorkerRequestKind.Final, pcm16Data, sampleRate, channels, cancellationToken));

    /// <inheritdoc />
    public void Dispose()
    {
        _requestLock.Dispose();
        DisposeWorkerResources();
    }

    private string? Transcribe(
        WorkerRequestKind requestKind,
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken)
    {
        if (!CanTranscribe || pcm16Data.IsEmpty)
        {
            return null;
        }

        try
        {
            var response = SendRequest(requestKind, pcm16Data, sampleRate, channels, cancellationToken);
            if (response.status == WorkerResponseStatus.Ok)
            {
                return string.IsNullOrWhiteSpace(response.message) ? null : response.message;
            }

            CanTranscribe = false;
            UnavailableReason = response.message;
            return null;
        }
        catch (Exception exception)
        {
            CanTranscribe = false;
            var diagnostic = _workerProcess?.GetDiagnosticSummary();
            UnavailableReason = string.IsNullOrWhiteSpace(diagnostic)
                ? exception.Message
                : $"{exception.Message} {diagnostic}";
            _logger.LogWarning($"The external transcription worker request failed:\n{exception}");
            if (!string.IsNullOrWhiteSpace(diagnostic))
            {
                _logger.LogWarning($"Worker diagnostic: {diagnostic}");
            }
            return null;
        }
    }

    private (WorkerResponseStatus status, string message) SendRequest(
        WorkerRequestKind requestKind,
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken)
    {
        _requestLock.Wait(cancellationToken);
        try
        {
            if (_pipe == null || _reader == null || _writer == null)
            {
                throw new InvalidOperationException("The transcription worker pipe is not connected.");
            }

            _writer.Write((byte)requestKind);
            if (requestKind != WorkerRequestKind.Ping)
            {
                _writer.Write(sampleRate);
                _writer.Write(channels);
                _writer.Write(pcm16Data.Length);
                WriteAudio(_pipe, pcm16Data);
            }

            _writer.Flush();

            var status = (WorkerResponseStatus)_reader.ReadByte();
            var message = _reader.ReadString();
            return (status, message);
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private static void WriteAudio(Stream stream, ReadOnlyMemory<byte> pcm16Data)
    {
        if (pcm16Data.IsEmpty)
        {
            return;
        }

        if (MemoryMarshal.TryGetArray(pcm16Data, out var segment) && segment.Array != null)
        {
            stream.Write(segment.Array, segment.Offset, segment.Count);
            return;
        }

        var rented = ArrayPool<byte>.Shared.Rent(pcm16Data.Length);
        try
        {
            pcm16Data.Span.CopyTo(rented);
            stream.Write(rented, 0, pcm16Data.Length);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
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

    private void DisposeWorkerResources()
    {
        _reader?.Dispose();
        _reader = null;

        _writer?.Dispose();
        _writer = null;

        _pipe?.Dispose();
        _pipe = null;

        _workerProcess?.Dispose();
        _workerProcess = null;
    }
}
