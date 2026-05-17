using System;
using System.Buffers;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Provides simple managed PCM downsampling for the local offline provider.
/// </summary>
internal static class Pcm16Downsampler
{
    private const int BytesPerSample = 2;

    /// <summary>
    /// Downsamples mono PCM16 audio to 16 kHz using integer-ratio decimation.
    /// </summary>
    public static RentedAudioBuffer DownsampleTo16Khz(ReadOnlySpan<byte> source, int sampleRate, byte channels)
    {
        if (channels != 1)
        {
            throw new NotSupportedException("Only mono PCM16 audio is supported.");
        }

        if (sampleRate == 16000)
        {
            var sameRate = ArrayPool<byte>.Shared.Rent(source.Length);
            source.CopyTo(sameRate);
            return new RentedAudioBuffer(sameRate, source.Length);
        }

        if (sampleRate != 48000)
        {
            throw new NotSupportedException($"Unsupported sample rate '{sampleRate}'.");
        }

        var sampleCount = source.Length / BytesPerSample;
        var outputSampleCount = sampleCount / 3;
        var outputLength = outputSampleCount * BytesPerSample;
        var output = ArrayPool<byte>.Shared.Rent(outputLength);

        var outputIndex = 0;
        for (var sampleIndex = 0; sampleIndex + 2 < sampleCount; sampleIndex += 3)
        {
            var byteIndex = sampleIndex * BytesPerSample;
            output[outputIndex++] = source[byteIndex];
            output[outputIndex++] = source[byteIndex + 1];
        }

        return new RentedAudioBuffer(output, outputLength);
    }
}
