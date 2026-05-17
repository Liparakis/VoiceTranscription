using System;
using System.IO;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Creates in-memory WAV streams for provider ingestion.
/// </summary>
internal static class WaveStreamFactory
{
    /// <summary>
    /// Wraps PCM16 mono audio in a minimal WAV container.
    /// </summary>
    public static MemoryStream CreatePcm16Mono(ReadOnlySpan<byte> pcm16Data, int sampleRate)
    {
        var wavLength = 44 + pcm16Data.Length;
        var buffer = new byte[wavLength];
        WriteWaveHeader(buffer, pcm16Data.Length, sampleRate);
        pcm16Data.CopyTo(buffer.AsSpan(44));
        return new MemoryStream(buffer, writable: false);
    }

    private static void WriteWaveHeader(Span<byte> destination, int pcmDataLength, int sampleRate)
    {
        destination[0] = (byte)'R';
        destination[1] = (byte)'I';
        destination[2] = (byte)'F';
        destination[3] = (byte)'F';
        WriteInt32(destination, 4, 36 + pcmDataLength);
        destination[8] = (byte)'W';
        destination[9] = (byte)'A';
        destination[10] = (byte)'V';
        destination[11] = (byte)'E';
        destination[12] = (byte)'f';
        destination[13] = (byte)'m';
        destination[14] = (byte)'t';
        destination[15] = (byte)' ';
        WriteInt32(destination, 16, 16);
        WriteInt16(destination, 20, 1);
        WriteInt16(destination, 22, 1);
        WriteInt32(destination, 24, sampleRate);
        WriteInt32(destination, 28, sampleRate * 2);
        WriteInt16(destination, 32, 2);
        WriteInt16(destination, 34, 16);
        destination[36] = (byte)'d';
        destination[37] = (byte)'a';
        destination[38] = (byte)'t';
        destination[39] = (byte)'a';
        WriteInt32(destination, 40, pcmDataLength);
    }

    private static void WriteInt16(Span<byte> destination, int offset, short value)
    {
        destination[offset] = (byte)(value & 0xFF);
        destination[offset + 1] = (byte)((value >> 8) & 0xFF);
    }

    private static void WriteInt32(Span<byte> destination, int offset, int value)
    {
        destination[offset] = (byte)(value & 0xFF);
        destination[offset + 1] = (byte)((value >> 8) & 0xFF);
        destination[offset + 2] = (byte)((value >> 16) & 0xFF);
        destination[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}
