using System;
using VoiceTranscription.Api.Enums;
using VoiceTranscription.Protocol;

namespace VoiceTranscription.Api.Models.Worker;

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

    /// <summary>
    /// Gets the UTC date and time when the request occurred.
    /// </summary>
    private DateTime OccurredAtUtc { get; }

    /// <summary>
    /// Gets the kind of the worker request.
    /// </summary>
    public WorkerRequestKind RequestKind { get; }

    /// <summary>
    /// Gets the transcription backend used for this request.
    /// </summary>
    private TranscriptionBackend Backend { get; }

    /// <summary>
    /// Gets the number of PCM bytes in the audio payload.
    /// </summary>
    public int PcmBytes { get; }

    /// <summary>
    /// Gets the sample rate of the input audio in Hz.
    /// </summary>
    private int SampleRate { get; }

    /// <summary>
    /// Gets the number of audio channels in the input audio.
    /// </summary>
    private byte Channels { get; }

    /// <summary>
    /// Gets the number of output samples processed, or null if not applicable.
    /// </summary>
    private int? OutputSampleCount { get; }

    /// <summary>
    /// Gets the total round-trip elapsed time in milliseconds (managed overhead + native processing).
    /// </summary>
    public double RoundTripElapsedMs { get; }

    /// <summary>
    /// Gets the total native processing elapsed time in milliseconds.
    /// </summary>
    public double NativeTotalElapsedMs { get; }

    /// <summary>
    /// Gets the elapsed time for reading audio in milliseconds.
    /// </summary>
    public double ReadElapsedMs { get; }

    /// <summary>
    /// Gets the elapsed time for audio format conversion in milliseconds.
    /// </summary>
    public double ConvertElapsedMs { get; }

    /// <summary>
    /// Gets the elapsed time for Whisper model inference in milliseconds.
    /// </summary>
    public double WhisperElapsedMs { get; }

    /// <summary>
    /// Gets the elapsed time for text assembly in milliseconds.
    /// </summary>
    public double TextAssemblyElapsedMs { get; }

    /// <summary>
    /// Gets the elapsed time for generating the response in milliseconds.
    /// </summary>
    public double ResponseElapsedMs { get; }

    /// <summary>
    /// Gets a value indicating whether the sample was collected in steady state (i.e. not during warmup).
    /// </summary>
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
