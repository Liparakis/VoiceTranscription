using System.Collections.Generic;

namespace VoiceTranscription.Api.Models.Worker;

/// <summary>
/// Immutable snapshot of aggregated worker profiling data for the debug UI.
/// </summary>
public sealed class WorkerProfilingSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerProfilingSnapshot"/> class.
    /// </summary>
    public WorkerProfilingSnapshot(
        IReadOnlyList<WorkerProfilingAggregateRow> requestKindRows,
        IReadOnlyList<WorkerProfilingAggregateRow> payloadBucketRows,
        WorkerProfilingStageBreakdown stageBreakdown,
        int totalSampleCount,
        int steadyStateSampleCount,
        int excludedWarmupSampleCount
    ) {
        RequestKindRows = requestKindRows;
        PayloadBucketRows = payloadBucketRows;
        StageBreakdown = stageBreakdown;
        TotalSampleCount = totalSampleCount;
        SteadyStateSampleCount = steadyStateSampleCount;
        ExcludedWarmupSampleCount = excludedWarmupSampleCount;
    }

    /// <summary>
    /// Gets the aggregated rows grouped by request kind.
    /// </summary>
    public IReadOnlyList<WorkerProfilingAggregateRow> RequestKindRows { get; }

    /// <summary>
    /// Gets the aggregated rows grouped by payload size bucket.
    /// </summary>
    public IReadOnlyList<WorkerProfilingAggregateRow> PayloadBucketRows { get; }

    /// <summary>
    /// Gets the median stage timings across the current profiling sample set.
    /// </summary>
    public WorkerProfilingStageBreakdown StageBreakdown { get; }

    /// <summary>
    /// Gets the total number of samples collected.
    /// </summary>
    public int TotalSampleCount { get; }

    /// <summary>
    /// Gets the number of steady-state samples collected.
    /// </summary>
    public int SteadyStateSampleCount { get; }

    /// <summary>
    /// Gets the number of warmup samples excluded from aggregations.
    /// </summary>
    public int ExcludedWarmupSampleCount { get; }
}

/// <summary>
/// Aggregated profiling metrics for one request group.
/// </summary>
public sealed class WorkerProfilingAggregateRow {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerProfilingAggregateRow"/> class.
    /// </summary>
    /// <param name="label">The label of the request group.</param>
    /// <param name="sampleCount">The number of samples in the group.</param>
    /// <param name="medianRoundTripMs">The median round trip time in milliseconds.</param>
    /// <param name="p95RoundTripMs">The 95th percentile round trip time in milliseconds.</param>
    /// <param name="medianNativeTotalMs">The median native total time in milliseconds.</param>
    /// <param name="medianWhisperMs">The median Whisper engine inference time in milliseconds.</param>
    /// <param name="medianConvertMs">The median conversion time in milliseconds.</param>
    /// <param name="medianManagedOverheadMs">The median managed overhead time in milliseconds.</param>
    public WorkerProfilingAggregateRow(
        string label,
        int sampleCount,
        double medianRoundTripMs,
        double p95RoundTripMs,
        double medianNativeTotalMs,
        double medianWhisperMs,
        double medianConvertMs,
        double medianManagedOverheadMs
    ) {
        Label = label;
        SampleCount = sampleCount;
        MedianRoundTripMs = medianRoundTripMs;
        P95RoundTripMs = p95RoundTripMs;
        MedianNativeTotalMs = medianNativeTotalMs;
        MedianWhisperMs = medianWhisperMs;
        MedianConvertMs = medianConvertMs;
        MedianManagedOverheadMs = medianManagedOverheadMs;
    }

    /// <summary>
    /// Gets the label of the request group.
    /// </summary>
    public string Label { get; }

    /// <summary>
    /// Gets the number of samples in the group.
    /// </summary>
    public int SampleCount { get; }

    /// <summary>
    /// Gets the median round-trip latency in milliseconds.
    /// </summary>
    public double MedianRoundTripMs { get; }

    /// <summary>
    /// Gets the 95th percentile round-trip latency in milliseconds.
    /// </summary>
    public double P95RoundTripMs { get; }

    /// <summary>
    /// Gets the median native processing duration in milliseconds.
    /// </summary>
    public double MedianNativeTotalMs { get; }

    /// <summary>
    /// Gets the median Whisper engine processing duration in milliseconds.
    /// </summary>
    public double MedianWhisperMs { get; }

    /// <summary>
    /// Gets the median audio conversion/resampling duration in milliseconds.
    /// </summary>
    public double MedianConvertMs { get; }

    /// <summary>
    /// Gets the median managed layer overhead duration in milliseconds.
    /// </summary>
    public double MedianManagedOverheadMs { get; }
}

/// <summary>
/// Median stage timings across the current profiling sample set.
/// </summary>
public sealed class WorkerProfilingStageBreakdown {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerProfilingStageBreakdown"/> class.
    /// </summary>
    /// <param name="readMedianMs">The median audio read time in milliseconds.</param>
    /// <param name="convertMedianMs">The median audio conversion time in milliseconds.</param>
    /// <param name="whisperMedianMs">The median Whisper processing time in milliseconds.</param>
    /// <param name="textAssemblyMedianMs">The median text assembly time in milliseconds.</param>
    /// <param name="responseMedianMs">The median response serialization/sending time in milliseconds.</param>
    /// <param name="nativeTotalMedianMs">The median native processing total time in milliseconds.</param>
    /// <param name="roundTripMedianMs">The median total round-trip time in milliseconds.</param>
    public WorkerProfilingStageBreakdown(
        double readMedianMs,
        double convertMedianMs,
        double whisperMedianMs,
        double textAssemblyMedianMs,
        double responseMedianMs,
        double nativeTotalMedianMs,
        double roundTripMedianMs
    ) {
        ReadMedianMs = readMedianMs;
        ConvertMedianMs = convertMedianMs;
        WhisperMedianMs = whisperMedianMs;
        TextAssemblyMedianMs = textAssemblyMedianMs;
        ResponseMedianMs = responseMedianMs;
        NativeTotalMedianMs = nativeTotalMedianMs;
        RoundTripMedianMs = roundTripMedianMs;
    }

    /// <summary>
    /// Gets the median audio read latency in milliseconds.
    /// </summary>
    public double ReadMedianMs { get; }

    /// <summary>
    /// Gets the median audio conversion/resampling latency in milliseconds.
    /// </summary>
    public double ConvertMedianMs { get; }

    /// <summary>
    /// Gets the median Whisper inference latency in milliseconds.
    /// </summary>
    public double WhisperMedianMs { get; }

    /// <summary>
    /// Gets the median text assembly and punctuation latency in milliseconds.
    /// </summary>
    public double TextAssemblyMedianMs { get; }

    /// <summary>
    /// Gets the median response generation/delivery latency in milliseconds.
    /// </summary>
    public double ResponseMedianMs { get; }

    /// <summary>
    /// Gets the median total native (C++) processing latency in milliseconds.
    /// </summary>
    public double NativeTotalMedianMs { get; }

    /// <summary>
    /// Gets the median total round-trip (managed + native) latency in milliseconds.
    /// </summary>
    public double RoundTripMedianMs { get; }
}
