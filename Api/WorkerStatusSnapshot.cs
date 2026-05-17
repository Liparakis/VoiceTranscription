using System;

namespace VoiceTranscription.Api;

/// <summary>
/// Immutable snapshot of the external worker status exposed to observers and UI.
/// </summary>
public sealed class WorkerStatusSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerStatusSnapshot"/> class.
    /// </summary>
    public WorkerStatusSnapshot(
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
        double? lastFinalLatencyMs,
        DateTime updatedAtUtc,
        int? workerProcessId,
        float? transcriptionWorkPercent,
        bool isWorkerBusy
    ) {
        State = state;
        ActiveModelPreset = activeModelPreset;
        ActiveModelPath = activeModelPath;
        RequestedBackend = requestedBackend;
        ActualBackend = actualBackend;
        PartialsEnabled = partialsEnabled;
        FallbackToCpu = fallbackToCpu;
        LastError = lastError;
        LastWarning = lastWarning;
        LastRequestLatencyMs = lastRequestLatencyMs;
        LastFinalLatencyMs = lastFinalLatencyMs;
        UpdatedAtUtc = updatedAtUtc;
        WorkerProcessId = workerProcessId;
        TranscriptionWorkPercent = transcriptionWorkPercent;
        IsWorkerBusy = isWorkerBusy;
    }

    /// <summary>
    /// Gets the worker lifecycle state.
    /// </summary>
    public WorkerLifecycleState State { get; }

    /// <summary>
    /// Gets the active model preset.
    /// </summary>
    public TranscriptionModelPreset ActiveModelPreset { get; }

    /// <summary>
    /// Gets the active model path.
    /// </summary>
    public string ActiveModelPath { get; }

    /// <summary>
    /// Gets the backend that was requested.
    /// </summary>
    public TranscriptionBackend RequestedBackend { get; }

    /// <summary>
    /// Gets the backend that is actually active.
    /// </summary>
    public TranscriptionBackend ActualBackend { get; }

    /// <summary>
    /// Gets a value indicating whether partial transcription is enabled.
    /// </summary>
    public bool PartialsEnabled { get; }

    /// <summary>
    /// Gets a value indicating whether CPU fallback is allowed.
    /// </summary>
    public bool FallbackToCpu { get; }

    /// <summary>
    /// Gets the last error, if any.
    /// </summary>
    public string? LastError { get; }

    /// <summary>
    /// Gets the last warning, if any.
    /// </summary>
    public string? LastWarning { get; }

    /// <summary>
    /// Gets the most recent request round-trip latency in milliseconds.
    /// </summary>
    public double? LastRequestLatencyMs { get; }

    /// <summary>
    /// Gets the most recent final transcription latency in milliseconds.
    /// </summary>
    public double? LastFinalLatencyMs { get; }

    /// <summary>
    /// Gets the UTC timestamp for this snapshot.
    /// </summary>
    public DateTime UpdatedAtUtc { get; }

    /// <summary>
    /// Gets the external worker process id when available.
    /// </summary>
    public int? WorkerProcessId { get; }

    /// <summary>
    /// Gets one coarse worker-side transcription activity percentage when available.
    /// </summary>
    public float? TranscriptionWorkPercent { get; }

    /// <summary>
    /// Gets a value indicating whether the worker is currently processing one request.
    /// </summary>
    public bool IsWorkerBusy { get; }
}
