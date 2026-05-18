using System;
using VoiceTranscription.Protocol;

namespace VoiceTranscription.Api;

/// <summary>
/// Immutable attribution sample captured for one worker request.
/// </summary>
public sealed class WorkerRequestProfilingSample {
    /// <summary>
    /// Initializes a new instance of the <see cref="WorkerRequestProfilingSample"/> class.
    /// </summary>
    public WorkerRequestProfilingSample(
        DateTime occurredAtUtc,
        WorkerRequestKind requestKind,
        TranscriptionBackend backend,
        int pcmBytes,
        int sampleRate,
        byte channels,
        int? outputSampleCount,
        double roundTripElapsedMs,
        double nativeTotalElapsedMs,
        double readElapsedMs,
        double convertElapsedMs,
        double whisperElapsedMs,
        double textAssemblyElapsedMs,
        double responseElapsedMs,
        bool isSteadyState
    ) {
        OccurredAtUtc = occurredAtUtc;
        RequestKind = requestKind;
        Backend = backend;
        PcmBytes = pcmBytes;
        SampleRate = sampleRate;
        Channels = channels;
        OutputSampleCount = outputSampleCount;
        RoundTripElapsedMs = roundTripElapsedMs;
        NativeTotalElapsedMs = nativeTotalElapsedMs;
        ReadElapsedMs = readElapsedMs;
        ConvertElapsedMs = convertElapsedMs;
        WhisperElapsedMs = whisperElapsedMs;
        TextAssemblyElapsedMs = textAssemblyElapsedMs;
        ResponseElapsedMs = responseElapsedMs;
        IsSteadyState = isSteadyState;
    }

    public DateTime OccurredAtUtc { get; }

    public WorkerRequestKind RequestKind { get; }

    public TranscriptionBackend Backend { get; }

    public int PcmBytes { get; }

    public int SampleRate { get; }

    public byte Channels { get; }

    public int? OutputSampleCount { get; }

    public double RoundTripElapsedMs { get; }

    public double NativeTotalElapsedMs { get; }

    public double ReadElapsedMs { get; }

    public double ConvertElapsedMs { get; }

    public double WhisperElapsedMs { get; }

    public double TextAssemblyElapsedMs { get; }

    public double ResponseElapsedMs { get; }

    public bool IsSteadyState { get; }

    /// <summary>
    /// Creates one copy of this sample with the supplied managed round-trip duration.
    /// </summary>
    public WorkerRequestProfilingSample WithRoundTrip(double roundTripElapsedMs) =>
        new(
            OccurredAtUtc,
            RequestKind,
            Backend,
            PcmBytes,
            SampleRate,
            Channels,
            OutputSampleCount,
            roundTripElapsedMs,
            NativeTotalElapsedMs,
            ReadElapsedMs,
            ConvertElapsedMs,
            WhisperElapsedMs,
            TextAssemblyElapsedMs,
            ResponseElapsedMs,
            IsSteadyState
        );

    /// <summary>
    /// Creates one copy of this sample with the supplied steady-state classification.
    /// </summary>
    public WorkerRequestProfilingSample WithSteadyState(bool isSteadyState) =>
        new(
            OccurredAtUtc,
            RequestKind,
            Backend,
            PcmBytes,
            SampleRate,
            Channels,
            OutputSampleCount,
            RoundTripElapsedMs,
            NativeTotalElapsedMs,
            ReadElapsedMs,
            ConvertElapsedMs,
            WhisperElapsedMs,
            TextAssemblyElapsedMs,
            ResponseElapsedMs,
            isSteadyState
        );
}
