using System.Collections.Generic;

namespace VoiceTranscription.Api.Models;

/// <summary>
/// Immutable snapshot of aggregated worker profiling data for the debug UI.
/// </summary>
public sealed class WorkerProfilingSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerProfilingSnapshot"/> class.
    /// </summary>
    public WorkerProfilingSnapshot(
        IReadOnlyList<WorkerRequestProfilingSample> recentSamples,
        IReadOnlyList<WorkerProfilingAggregateRow> requestKindRows,
        IReadOnlyList<WorkerProfilingAggregateRow> payloadBucketRows,
        WorkerProfilingStageBreakdown stageBreakdown,
        int totalSampleCount,
        int steadyStateSampleCount,
        int excludedWarmupSampleCount
    ) {
        RecentSamples = recentSamples;
        RequestKindRows = requestKindRows;
        PayloadBucketRows = payloadBucketRows;
        StageBreakdown = stageBreakdown;
        TotalSampleCount = totalSampleCount;
        SteadyStateSampleCount = steadyStateSampleCount;
        ExcludedWarmupSampleCount = excludedWarmupSampleCount;
    }

    public IReadOnlyList<WorkerRequestProfilingSample> RecentSamples { get; }

    public IReadOnlyList<WorkerProfilingAggregateRow> RequestKindRows { get; }

    public IReadOnlyList<WorkerProfilingAggregateRow> PayloadBucketRows { get; }

    public WorkerProfilingStageBreakdown StageBreakdown { get; }

    public int TotalSampleCount { get; }

    public int SteadyStateSampleCount { get; }

    public int ExcludedWarmupSampleCount { get; }
}

/// <summary>
/// Aggregated profiling metrics for one request group.
/// </summary>
public sealed class WorkerProfilingAggregateRow {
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

    public string Label { get; }

    public int SampleCount { get; }

    public double MedianRoundTripMs { get; }

    public double P95RoundTripMs { get; }

    public double MedianNativeTotalMs { get; }

    public double MedianWhisperMs { get; }

    public double MedianConvertMs { get; }

    public double MedianManagedOverheadMs { get; }
}

/// <summary>
/// Median stage timings across the current profiling sample set.
/// </summary>
public sealed class WorkerProfilingStageBreakdown {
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

    public double ReadMedianMs { get; }

    public double ConvertMedianMs { get; }

    public double WhisperMedianMs { get; }

    public double TextAssemblyMedianMs { get; }

    public double ResponseMedianMs { get; }

    public double NativeTotalMedianMs { get; }

    public double RoundTripMedianMs { get; }
}
