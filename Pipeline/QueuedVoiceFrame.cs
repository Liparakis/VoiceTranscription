using System;
using System.Buffers;
using SsmpVoiceChat.Common;

namespace VoiceTranscription.Pipeline;

/// <summary>
/// Represents an owned copy of one voice frame that can safely outlive the source callback.
/// </summary>
internal sealed class QueuedVoiceFrame : IDisposable
{
    private readonly byte[] _buffer;
    private bool _disposed;

    private QueuedVoiceFrame(
        byte[] buffer,
        int length,
        bool hasSpeech,
        int sampleRate,
        byte channels,
        int frameDurationMs,
        DateTime receivedAtUtc)
    {
        _buffer = buffer;
        Length = length;
        HasSpeech = hasSpeech;
        SampleRate = sampleRate;
        Channels = channels;
        FrameDurationMs = frameDurationMs;
        ReceivedAtUtc = receivedAtUtc;
    }

    /// <summary>
    /// Gets the frame byte length.
    /// </summary>
    private int Length { get; }

    /// <summary>
    /// Gets a value indicating whether the frame contained speech according to the upstream VAD.
    /// </summary>
    public bool HasSpeech { get; }

    /// <summary>
    /// Gets the frame sample rate.
    /// </summary>
    public int SampleRate { get; }

    /// <summary>
    /// Gets the frame channel count.
    /// </summary>
    public byte Channels { get; }

    /// <summary>
    /// Gets the frame duration in milliseconds.
    /// </summary>
    public int FrameDurationMs { get; }

    /// <summary>
    /// Gets the UTC receive timestamp.
    /// </summary>
    public DateTime ReceivedAtUtc { get; }

    /// <summary>
    /// Attempts to create a queued frame from the upstream event payload.
    /// </summary>
    public static bool TryCreate(VoiceFrameEventArgs eventArgs, out QueuedVoiceFrame? frame)
    {
        frame = null;

        if (eventArgs.Source != VoiceFrameSource.LocalMicrophone || eventArgs.Pcm16Data.IsEmpty)
        {
            return false;
        }

        var length = eventArgs.Pcm16Data.Length;
        var buffer = ArrayPool<byte>.Shared.Rent(length);
        eventArgs.Pcm16Data.Span.CopyTo(buffer.AsSpan(0, length));
        frame = new QueuedVoiceFrame(
            buffer,
            length,
            eventArgs.HasSpeech,
            eventArgs.SampleRate,
            eventArgs.Channels,
            eventArgs.FrameDurationMs,
            DateTime.UtcNow);
        return true;
    }

    /// <summary>
    /// Returns the owned frame bytes.
    /// </summary>
    public ReadOnlySpan<byte> AsSpan() => _buffer.AsSpan(0, Length);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
    }
}
