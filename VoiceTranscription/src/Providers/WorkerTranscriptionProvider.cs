using System;
using System.Buffers;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using BepInEx.Logging;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Configuration;
using VoiceTranscription.ModelManagement;
using VoiceTranscription.Protocol;
using VoiceTranscription.Providers.Interfaces;

namespace VoiceTranscription.Providers;

/// <summary>
/// Owns the external worker lifecycle and forwards transcription requests over a named pipe.
/// </summary>
internal sealed class WorkerTranscriptionProvider : ITranscriptionProvider {
    private const int ProfilingWarmupRequestCount = 3;
    private readonly TranscriptionConfigStore _configStore;
    private readonly ModelManager _modelManager;
    private readonly ManualLogSource _logger;
    private readonly WorkerProfilingStore _profilingStore = new();
    private readonly SemaphoreSlim _requestLock = new(1, 1);
    private readonly object _stateSync = new();
    private WorkerProcessHost? _workerProcess;
    private NamedPipeClientStream? _pipe;
    private BinaryReader? _reader;
    private BinaryWriter? _writer;
    private WorkerStatusSnapshot _status;
    private bool _hasAttemptedAutoRestart;
    private int _activeRequestCount;
    private int _profilingWarmupRemaining = ProfilingWarmupRequestCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerTranscriptionProvider"/> class.
    /// </summary>
    public WorkerTranscriptionProvider(
        TranscriptionConfigStore configStore,
        ModelManager modelManager,
        ManualLogSource logger
    ) {
        _configStore = configStore;
        _modelManager = modelManager;
        _logger = logger;
        var config = _configStore.CreateSnapshot();
        _status = CreateStatus(
            WorkerLifecycleState.Stopped,
            config.ModelPreset,
            _modelManager.ResolveModelPath(config.ModelPreset, config.ModelPath),
            config.Backend,
            TranscriptionBackend.Cpu,
            config.EnablePartialResults,
            config.FallbackToCpu,
            lastError: null,
            lastWarning: null,
            lastRequestLatencyMs: null,
            lastFinalLatencyMs: null
        );
    }

    /// <summary>
    /// Raised when the externally visible worker status changes.
    /// </summary>
    public event Action<WorkerStatusSnapshot>? StatusChanged;

    /// <inheritdoc />
    public bool CanTranscribe =>
        _status.State is WorkerLifecycleState.Running or WorkerLifecycleState.Degraded;

    /// <inheritdoc />
    public string? UnavailableReason => _status.LastError;

    /// <summary>
    /// Gets the current worker status.
    /// </summary>
    public WorkerStatusSnapshot GetStatus() => _status;

    /// <summary>
    /// Gets one aggregated profiling snapshot for the debug UI.
    /// </summary>
    public WorkerProfilingSnapshot GetProfilingSnapshot() => _profilingStore.CreateSnapshot();

    /// <inheritdoc />
    public void Initialize() {
        Start();
    }

    /// <summary>
    /// Starts the external worker if it is not already running.
    /// </summary>
    public void Start() {
        if (CanTranscribe || _status.State == WorkerLifecycleState.Starting) {
            return;
        }

        StartCore();
    }

    /// <summary>
    /// Stops the worker and clears its active connection.
    /// </summary>
    public void Stop() {
        DisposeWorkerResources();
        PublishStatus(
            CreateStatus(
                WorkerLifecycleState.Stopped,
                _status.ActiveModelPreset,
                _status.ActiveModelPath,
                _status.RequestedBackend,
                _status.ActualBackend,
                _configStore.CreateSnapshot().EnablePartialResults,
                _status.FallbackToCpu,
                lastError: null,
                lastWarning: null,
                lastRequestLatencyMs: _status.LastRequestLatencyMs,
                lastFinalLatencyMs: _status.LastFinalLatencyMs
            )
        );
    }

    /// <summary>
    /// Restarts the worker using the current runtime selection.
    /// </summary>
    public void Restart() {
        Stop();
        StartCore();
    }

    /// <summary>
    /// Applies a model/backend change by restarting the worker with the new runtime selection.
    /// </summary>
    public void ApplyModelAndBackendChange(
        TranscriptionModelPreset preset,
        string modelPath,
        TranscriptionBackend backend
    ) {
        PublishStatus(
            CreateStatus(
                WorkerLifecycleState.Starting,
                preset,
                _modelManager.ResolveModelPath(preset, modelPath),
                backend,
                _status.ActualBackend,
                _configStore.CreateSnapshot().EnablePartialResults,
                _configStore.CreateSnapshot().FallbackToCpu,
                lastError: null,
                lastWarning: null,
                lastRequestLatencyMs: _status.LastRequestLatencyMs,
                lastFinalLatencyMs: _status.LastFinalLatencyMs
            )
        );

        Stop();
        StartCore(preset, modelPath, backend);
    }

    /// <inheritdoc />
    public ValueTask<string?> TranscribePartialAsync(
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    )
        => new(TranscribeAsync(WorkerRequestKind.Partial, pcm16Data, sampleRate, channels, cancellationToken));

    /// <inheritdoc />
    public ValueTask<string?> TranscribeFinalAsync(
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    )
        => new(TranscribeAsync(WorkerRequestKind.Final, pcm16Data, sampleRate, channels, cancellationToken));

    /// <inheritdoc />
    public void Dispose() {
        _requestLock.Dispose();
        DisposeWorkerResources();
    }

    private void StartCore() {
        StartCore(_status.ActiveModelPreset, _status.ActiveModelPath, _status.RequestedBackend);
    }

    private void StartCore(TranscriptionModelPreset preset, string modelPath, TranscriptionBackend backend) {
        var config = _configStore.CreateSnapshot();
        var resolvedModelPath = _modelManager.ResolveModelPath(preset, modelPath);
        PublishStatus(
            CreateStatus(
                WorkerLifecycleState.Starting,
                preset,
                resolvedModelPath,
                backend,
                TranscriptionBackend.Cpu,
                config.EnablePartialResults,
                config.FallbackToCpu,
                lastError: null,
                lastWarning: null,
                lastRequestLatencyMs: _status.LastRequestLatencyMs,
                lastFinalLatencyMs: _status.LastFinalLatencyMs
            )
        );

        if (!File.Exists(resolvedModelPath)) {
            PublishFailure($"Whisper model asset was not found at '{resolvedModelPath}'.", lastWarning: null);
            return;
        }

        var pipeName = "VoiceTranscription-" + Guid.NewGuid().ToString("N");
        try {
            _workerProcess = WorkerProcessHost.Start(
                config.WorkerExecutablePath,
                pipeName,
                resolvedModelPath,
                config.Language,
                backend,
                config.FallbackToCpu,
                config.WorkerThreadCount,
                _logger
            );

            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None);
            pipe.Connect(config.WorkerStartupTimeoutMs);

            _pipe = pipe;
            _reader = new BinaryReader(pipe);
            _writer = new BinaryWriter(pipe);

            var response = ExecuteRequestWithTimeoutAsync(
                               WorkerRequestKind.Ping, ReadOnlyMemory<byte>.Empty, 0, 0, CancellationToken.None
                           )
                           .GetAwaiter()
                           .GetResult();
            var actualBackend = ParseBackend(response.Message);
            var warning = BuildBackendWarning(backend, actualBackend, config.FallbackToCpu);
            var failureMessage = BuildBackendFailure(backend, actualBackend, config.FallbackToCpu);
            var state = failureMessage != null
                ? WorkerLifecycleState.Failed
                : IsCompatibleBackendSelection(backend, actualBackend)
                    ? WorkerLifecycleState.Running
                    : WorkerLifecycleState.Degraded;

            PublishStatus(
                CreateStatus(
                    state,
                    preset,
                    resolvedModelPath,
                    backend,
                    actualBackend,
                    config.EnablePartialResults,
                    config.FallbackToCpu,
                    lastError: failureMessage,
                    lastWarning: warning,
                    lastRequestLatencyMs: null,
                    lastFinalLatencyMs: null
                )
            );

            if (failureMessage != null) {
                DisposeWorkerResources();
            } else {
                _profilingWarmupRemaining = ProfilingWarmupRequestCount;
            }

            _hasAttemptedAutoRestart = false;
        } catch (Exception exception) {
            var diagnostic = _workerProcess?.GetDiagnosticSummary();
            var message = string.IsNullOrWhiteSpace(diagnostic)
                ? exception.Message
                : $"{exception.Message} {diagnostic}";
            _logger.LogWarning($"Failed to initialize the external transcription worker:\n{exception}");
            if (!string.IsNullOrWhiteSpace(diagnostic)) {
                _logger.LogWarning($"Worker diagnostic: {diagnostic}");
            }

            DisposeWorkerResources();
            PublishFailure(message, lastWarning: null);
        }
    }

    private async Task<string?> TranscribeAsync(
        WorkerRequestKind requestKind,
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    ) {
        if (!CanTranscribe || pcm16Data.IsEmpty) {
            return null;
        }

        try {
            var stopwatch = Stopwatch.StartNew();
            var response = await ExecuteRequestWithTimeoutAsync(
                requestKind, pcm16Data, sampleRate, channels, cancellationToken
            ).ConfigureAwait(false);
            stopwatch.Stop();
            if (response.ProfilingSample != null) {
                var profilingSample = response.ProfilingSample.WithRoundTrip(stopwatch.Elapsed.TotalMilliseconds);
                if (requestKind != WorkerRequestKind.Ping) {
                    var isSteadyState = _profilingWarmupRemaining <= 0;
                    profilingSample = profilingSample.WithSteadyState(isSteadyState);
                    if (_profilingWarmupRemaining > 0) {
                        _profilingWarmupRemaining--;
                    }
                }

                _profilingStore.Add(profilingSample);
            }

            if (response.Status == WorkerResponseStatus.Ok) {
                var text = string.IsNullOrWhiteSpace(response.Message) ? null : response.Message;
                //LogRequestResult(requestKind, pcm16Data.Length, sampleRate, channels, response.status,
                // stopwatch.Elapsed, text);
                PublishStatus(
                    CreateStatus(
                        _status.State,
                        _status.ActiveModelPreset,
                        _status.ActiveModelPath,
                        _status.RequestedBackend,
                        _status.ActualBackend,
                        _configStore.CreateSnapshot().EnablePartialResults,
                        _status.FallbackToCpu,
                        lastError: null,
                        lastWarning: _status.LastWarning,
                        lastRequestLatencyMs: stopwatch.Elapsed.TotalMilliseconds,
                        lastFinalLatencyMs: requestKind == WorkerRequestKind.Final
                            ? stopwatch.Elapsed.TotalMilliseconds
                            : _status.LastFinalLatencyMs
                    )
                );
                return text;
            }

            //LogRequestResult(requestKind, pcm16Data.Length, sampleRate, channels, response.status, stopwatch.Elapsed,
            // response.message);
            HandleRuntimeFailure(response.Message, null);
            return null;
        } catch (Exception exception) {
            HandleRuntimeFailure(exception.Message, exception);
            return null;
        }
    }

    private async Task<WorkerProfilingResponse> ExecuteRequestWithTimeoutAsync(
        WorkerRequestKind requestKind,
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    ) {
        await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try {
            var config = _configStore.CreateSnapshot();
            PublishBusyStatus(true);
            var requestTask = Task.Run(
                () => SendRequestCore(requestKind, pcm16Data, sampleRate, channels), CancellationToken.None
            );
            var timeoutTask = Task.Delay(config.WorkerRequestTimeoutMs, cancellationToken);
            var completedTask = await Task.WhenAny(requestTask, timeoutTask).ConfigureAwait(false);
            if (completedTask != requestTask) {
                DisposeWorkerResources();
                throw new TimeoutException(
                    $"The worker request exceeded the configured timeout of {config.WorkerRequestTimeoutMs} ms."
                );
            }

            return await requestTask.ConfigureAwait(false);
        } finally {
            PublishBusyStatus(false);
            _requestLock.Release();
        }
    }

    private WorkerProfilingResponse SendRequestCore(
        WorkerRequestKind requestKind,
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels
    ) {
        if (_pipe == null || _reader == null || _writer == null) {
            throw new InvalidOperationException("The transcription worker pipe is not connected.");
        }

        _writer.Write((byte) requestKind);
        if (requestKind != WorkerRequestKind.Ping) {
            _writer.Write(sampleRate);
            _writer.Write(channels);
            _writer.Write(pcm16Data.Length);
            WriteAudio(_pipe, pcm16Data);
        }

        _writer.Flush();

        var status = (WorkerResponseStatus) _reader.ReadByte();
        var message = _reader.ReadString();
        var hasProfiling = _reader.ReadBoolean();
        if (!hasProfiling) {
            return new WorkerProfilingResponse(status, message, null);
        }

        var version = _reader.ReadByte();
        if (version != 2) {
            throw new InvalidDataException($"Unsupported worker profiling payload version: {version}.");
        }

        var profilingRequestKind = (WorkerRequestKind) _reader.ReadByte();
        var profilingBackend = (TranscriptionBackend) _reader.ReadInt32();
        var pcmBytes = _reader.ReadInt32();
        var profilingSampleRate = _reader.ReadInt32();
        var profilingChannels = _reader.ReadByte();
        var outputSampleCount = _reader.ReadInt32();
        var readElapsedUs = _reader.ReadInt32();
        var convertElapsedUs = _reader.ReadInt32();
        var whisperElapsedUs = _reader.ReadInt32();
        var textAssemblyElapsedUs = _reader.ReadInt32();
        var responseElapsedUs = _reader.ReadInt32();
        var totalElapsedUs = _reader.ReadInt32();

        var profilingSample = new WorkerRequestProfilingSample(
            DateTime.UtcNow,
            profilingRequestKind,
            profilingBackend,
            pcmBytes,
            profilingSampleRate,
            profilingChannels,
            outputSampleCount > 0 ? outputSampleCount : null,
            0d,
            totalElapsedUs / 1000d,
            readElapsedUs / 1000d,
            convertElapsedUs / 1000d,
            whisperElapsedUs / 1000d,
            textAssemblyElapsedUs / 1000d,
            responseElapsedUs / 1000d,
            isSteadyState: true
        );

        return new WorkerProfilingResponse(status, message, profilingSample);
    }

    private void HandleRuntimeFailure(string message, Exception? exception) {
        _logger.LogWarning(
            exception == null
                ? $"The external transcription worker request failed: {message}"
                : $"The external transcription worker request failed:\n{exception}"
        );
        PublishFailure(message, _status.LastWarning);

        if (_configStore.CreateSnapshot().WorkerAutoRestart && !_hasAttemptedAutoRestart) {
            _hasAttemptedAutoRestart = true;
            _logger.LogWarning("Attempting one bounded worker auto-restart after failure.");
            Restart();
        }
    }

    //private void LogRequestResult(
    //    WorkerRequestKind requestKind,
    //    int pcmBytes,
    //    int sampleRate,
    //    byte channels,
    //    WorkerResponseStatus status,
    //    TimeSpan elapsed,
    //    string? text
    //) {
    //    _logger.LogDebug(
    //        $"[WorkerRequest] kind={requestKind} status={status} " +
    //        $"pcmBytes={pcmBytes} sampleRate={sampleRate} channels={channels} " +
    //        $"elapsedMs={elapsed.TotalMilliseconds:F0} textBytes={text?.Length ?? 0} " +
    //        $"empty={(string.IsNullOrWhiteSpace(text) ? "true" : "false")}"
    //    );
    //}

    private void PublishFailure(string message, string? lastWarning) {
        PublishStatus(
            CreateStatus(
                WorkerLifecycleState.Failed,
                _status.ActiveModelPreset,
                _status.ActiveModelPath,
                _status.RequestedBackend,
                _status.ActualBackend,
                _configStore.CreateSnapshot().EnablePartialResults,
                _status.FallbackToCpu,
                lastError: message,
                lastWarning: lastWarning,
                lastRequestLatencyMs: _status.LastRequestLatencyMs,
                lastFinalLatencyMs: _status.LastFinalLatencyMs
            )
        );
    }

    private void PublishStatus(WorkerStatusSnapshot snapshot) {
        lock (_stateSync) {
            _status = snapshot;
        }

        StatusChanged?.Invoke(snapshot);
    }

    private static void WriteAudio(Stream stream, ReadOnlyMemory<byte> pcm16Data) {
        if (pcm16Data.IsEmpty) {
            return;
        }

        if (MemoryMarshal.TryGetArray(pcm16Data, out var segment) && segment.Array != null) {
            stream.Write(segment.Array, segment.Offset, segment.Count);
            return;
        }

        var rented = ArrayPool<byte>.Shared.Rent(pcm16Data.Length);
        try {
            pcm16Data.Span.CopyTo(rented);
            stream.Write(rented, 0, pcm16Data.Length);
        } finally {
            ArrayPool<byte>.Shared.Return(rented, clearArray: true);
        }
    }

    private static TranscriptionBackend ParseBackend(string message) {
        if (string.IsNullOrWhiteSpace(message)) {
            return TranscriptionBackend.Cpu;
        }

        var parts = message.Split('|');
        if (parts.Length >= 2 && Enum.TryParse(parts[1], ignoreCase: true, out TranscriptionBackend backend)) {
            return backend;
        }

        return TranscriptionBackend.Cpu;
    }

    private static bool IsCompatibleBackendSelection(
        TranscriptionBackend requestedBackend,
        TranscriptionBackend actualBackend
    ) {
        return requestedBackend switch {
            TranscriptionBackend.Cpu => actualBackend == TranscriptionBackend.Cpu,
            TranscriptionBackend.Vulkan => actualBackend == TranscriptionBackend.Vulkan,
            TranscriptionBackend.Auto => actualBackend == TranscriptionBackend.Cpu ||
                                         actualBackend == TranscriptionBackend.Vulkan,
            _ => actualBackend == requestedBackend,
        };
    }

    private static string? BuildBackendWarning(
        TranscriptionBackend requestedBackend,
        TranscriptionBackend actualBackend,
        bool fallbackToCpu
    ) {
        return requestedBackend switch {
            TranscriptionBackend.Vulkan when actualBackend == TranscriptionBackend.Cpu => fallbackToCpu
                ? "The preferred Vulkan backend was unavailable and the worker fell back to CPU."
                : "The worker did not start with the preferred Vulkan backend.",
            TranscriptionBackend.Auto when actualBackend == TranscriptionBackend.Cpu =>
                "Auto backend selected CPU because Vulkan was unavailable.",
            _ => null
        };
    }

    private static string? BuildBackendFailure(
        TranscriptionBackend requestedBackend,
        TranscriptionBackend actualBackend,
        bool fallbackToCpu
    ) {
        if (requestedBackend == TranscriptionBackend.Vulkan &&
            actualBackend != TranscriptionBackend.Vulkan &&
            !fallbackToCpu) {
            return
                "Vulkan was requested explicitly, but the worker did not start with the Vulkan backend and CPU fallback is disabled.";
        }

        return null;
    }

    private WorkerStatusSnapshot CreateStatus(
        WorkerLifecycleState state,
        TranscriptionModelPreset activeModelPreset,
        string activeModelPath,
        TranscriptionBackend requestedBackend,
        TranscriptionBackend actualBackend,
        bool partialsEnabled,
        bool fallbackToCpu,
        string? lastError,
        string? lastWarning,
        double? lastRequestLatencyMs,
        double? lastFinalLatencyMs
    ) {
        return new WorkerStatusSnapshot(
            state,
            activeModelPreset,
            activeModelPath,
            requestedBackend,
            actualBackend,
            partialsEnabled,
            fallbackToCpu,
            lastError,
            lastWarning,
            lastRequestLatencyMs,
            lastFinalLatencyMs,
            _workerProcess?.ProcessId,
            _activeRequestCount > 0 ? 100f : 0f,
            _activeRequestCount > 0
        );
    }

    private void PublishBusyStatus(bool isEnteringBusyState) {
        if (isEnteringBusyState) {
            Interlocked.Increment(ref _activeRequestCount);
        } else {
            var next = Interlocked.Decrement(ref _activeRequestCount);
            if (next < 0) {
                Interlocked.Exchange(ref _activeRequestCount, 0);
            }
        }

        PublishStatus(
            CreateStatus(
                _status.State,
                _status.ActiveModelPreset,
                _status.ActiveModelPath,
                _status.RequestedBackend,
                _status.ActualBackend,
                _configStore.CreateSnapshot().EnablePartialResults,
                _status.FallbackToCpu,
                _status.LastError,
                _status.LastWarning,
                _status.LastRequestLatencyMs,
                _status.LastFinalLatencyMs
            )
        );
    }

    private void DisposeWorkerResources() {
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
