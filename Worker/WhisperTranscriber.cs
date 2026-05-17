using System;
using System.Globalization;
using System.IO;
using System.Text;
using VoiceTranscription.Shared.Audio;
using Whisper.net;

namespace VoiceTranscription.Worker;

/// <summary>
/// Owns the worker-side Whisper model and exposes simple utterance transcription calls.
/// </summary>
internal sealed class WhisperTranscriber : IWorkerBackendTranscriber
{
    private readonly WhisperFactory _factory;
    private readonly string _language;
    private readonly int _threadCount;

    /// <summary>
    /// Initializes a new instance of the <see cref="WhisperTranscriber"/> class.
    /// </summary>
    public WhisperTranscriber(string modelPath, string language, int threadCount)
    {
        _factory = WhisperFactory.FromPath(modelPath);
        _language = ResolveLanguage(language);
        _threadCount = threadCount;
    }

    /// <inheritdoc />
    public string BackendName => "CPU";

    /// <summary>
    /// Produces a transcript for one PCM payload.
    /// </summary>
    public string? Transcribe(ReadOnlySpan<byte> pcm16Data, int sampleRate, byte channels)
    {
        using var downsampled = Pcm16Downsampler.DownsampleTo16Khz(pcm16Data, sampleRate, channels);
        using var wavStream = WaveStreamFactory.CreatePcm16Mono(downsampled.Memory.Span, 16000);
        var builder = new StringBuilder();
        using var processor = _factory.CreateBuilder()
            .WithLanguage(_language)
            // This worker transcribes one utterance at a time, so we avoid cross-utterance conditioning and
            // cap the thread count to trade lower CPU spikes for somewhat higher inference time when needed.
            .WithNoContext()
            .WithSingleSegment()
            .WithThreads(_threadCount)
            .WithSegmentEventHandler(segment =>
            {
                if (string.IsNullOrWhiteSpace(segment.Text))
                {
                    return;
                }

                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(segment.Text.Trim());
            })
            .Build();

        processor.Process(wavStream);

        return builder.Length == 0 ? null : builder.ToString();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _factory.Dispose();
    }

    private static string ResolveLanguage(string configuredLanguage)
    {
        if (string.IsNullOrWhiteSpace(configuredLanguage))
        {
            return "en";
        }

        try
        {
            return CultureInfo.GetCultureInfo(configuredLanguage).TwoLetterISOLanguageName;
        }
        catch (CultureNotFoundException)
        {
            return configuredLanguage;
        }
    }
}
