using System;
using System.Collections.Generic;
using System.Linq;
using VoiceTranscription.Api;
using VoiceTranscription.Protocol;

namespace VoiceTranscription.Providers;

/// <summary>
/// Stores a bounded in-memory history of worker profiling samples and builds UI snapshots.
/// </summary>
internal sealed class WorkerProfilingStore {
    private const int MaxRecentSamples = 64;
    private readonly object _sync = new();
    private readonly Queue<WorkerRequestProfilingSample> _recentSamples = new();
    private int _totalSampleCount;

    public void Add(WorkerRequestProfilingSample sample) {
        lock (_sync) {
            _recentSamples.Enqueue(sample);
            if (_recentSamples.Count > MaxRecentSamples) {
                _recentSamples.Dequeue();
            }

            _totalSampleCount++;
        }
    }

    public WorkerProfilingSnapshot CreateSnapshot() {
        WorkerRequestProfilingSample[] samples;
        int totalSampleCount;
        lock (_sync) {
            samples = _recentSamples.ToArray();
            totalSampleCount = _totalSampleCount;
        }

        Array.Reverse(samples);
        var steadyStateSamples = samples
            .Where(sample => sample.IsSteadyState && sample.RequestKind != WorkerRequestKind.Ping)
            .ToArray();
        var excludedWarmupSampleCount = samples.Count(sample => !sample.IsSteadyState && sample.RequestKind != WorkerRequestKind.Ping);
        var requestKindRows = BuildRequestKindRows(steadyStateSamples);
        var payloadBucketRows = BuildPayloadBucketRows(steadyStateSamples);
        var stageBreakdown = BuildStageBreakdown(steadyStateSamples);
        return new WorkerProfilingSnapshot(
            samples,
            requestKindRows,
            payloadBucketRows,
            stageBreakdown,
            totalSampleCount,
            steadyStateSamples.Length,
            excludedWarmupSampleCount
        );
    }

    private static IReadOnlyList<WorkerProfilingAggregateRow> BuildRequestKindRows(
        IReadOnlyCollection<WorkerRequestProfilingSample> samples
    ) {
        var rows = new List<WorkerProfilingAggregateRow>();
        foreach (var requestKind in new[] { WorkerRequestKind.Partial, WorkerRequestKind.Final }) {
            var grouped = samples.Where(sample => sample.RequestKind == requestKind).ToArray();
            if (grouped.Length == 0) {
                continue;
            }

            rows.Add(BuildAggregateRow(requestKind.ToString(), grouped));
        }

        return rows;
    }

    private static IReadOnlyList<WorkerProfilingAggregateRow> BuildPayloadBucketRows(
        IReadOnlyCollection<WorkerRequestProfilingSample> samples
    ) {
        return samples
            .Where(sample => sample.RequestKind != WorkerRequestKind.Ping)
            .GroupBy(sample => ClassifyPayloadBucket(sample.PcmBytes))
            .OrderBy(group => GetPayloadBucketOrder(group.Key))
            .Select(group => BuildAggregateRow(group.Key, group.ToArray()))
            .ToArray();
    }

    private static WorkerProfilingStageBreakdown BuildStageBreakdown(IReadOnlyCollection<WorkerRequestProfilingSample> samples) {
        if (samples.Count == 0) {
            return new WorkerProfilingStageBreakdown(0d, 0d, 0d, 0d, 0d, 0d, 0d);
        }

        return new WorkerProfilingStageBreakdown(
            Median(samples.Select(sample => sample.ReadElapsedMs)),
            Median(samples.Select(sample => sample.ConvertElapsedMs)),
            Median(samples.Select(sample => sample.WhisperElapsedMs)),
            Median(samples.Select(sample => sample.TextAssemblyElapsedMs)),
            Median(samples.Select(sample => sample.ResponseElapsedMs)),
            Median(samples.Select(sample => sample.NativeTotalElapsedMs)),
            Median(samples.Select(sample => sample.RoundTripElapsedMs))
        );
    }

    private static WorkerProfilingAggregateRow BuildAggregateRow(
        string label,
        IReadOnlyCollection<WorkerRequestProfilingSample> samples
    ) {
        return new WorkerProfilingAggregateRow(
            label,
            samples.Count,
            Median(samples.Select(sample => sample.RoundTripElapsedMs)),
            Percentile(samples.Select(sample => sample.RoundTripElapsedMs), 0.95d),
            Median(samples.Select(sample => sample.NativeTotalElapsedMs)),
            Median(samples.Select(sample => sample.WhisperElapsedMs)),
            Median(samples.Select(sample => sample.ConvertElapsedMs)),
            Median(samples.Select(sample => Math.Max(0d, sample.RoundTripElapsedMs - sample.NativeTotalElapsedMs)))
        );
    }

    private static string ClassifyPayloadBucket(int pcmBytes) =>
        pcmBytes switch {
            <= 48 * 1024 => "<= 48 KB",
            <= 96 * 1024 => "49-96 KB",
            <= 192 * 1024 => "97-192 KB",
            _ => "> 192 KB",
        };

    private static int GetPayloadBucketOrder(string label) =>
        label switch {
            "<= 48 KB" => 0,
            "49-96 KB" => 1,
            "97-192 KB" => 2,
            "> 192 KB" => 3,
            _ => int.MaxValue,
        };

    private static double Median(IEnumerable<double> values) => Percentile(values, 0.5d);

    private static double Percentile(IEnumerable<double> values, double percentile) {
        var ordered = values.OrderBy(value => value).ToArray();
        if (ordered.Length == 0) {
            return 0d;
        }

        var position = (ordered.Length - 1) * percentile;
        var lowerIndex = (int) Math.Floor(position);
        var upperIndex = (int) Math.Ceiling(position);
        if (lowerIndex == upperIndex) {
            return ordered[lowerIndex];
        }

        var fraction = position - lowerIndex;
        return ordered[lowerIndex] + ((ordered[upperIndex] - ordered[lowerIndex]) * fraction);
    }
}
