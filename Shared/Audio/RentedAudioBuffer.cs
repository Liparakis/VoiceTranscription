using System;
using System.Buffers;

namespace VoiceTranscription.Shared.Audio;

/// <summary>
/// Wraps one <see cref="ArrayPool{T}"/>-rented audio buffer.
/// </summary>
public readonly struct RentedAudioBuffer : IDisposable
{
    private readonly byte[]? _buffer;

    /// <summary>
    /// Initializes a new instance of the <see cref="RentedAudioBuffer"/> struct.
    /// </summary>
    public RentedAudioBuffer(byte[] buffer, int length)
    {
        _buffer = buffer;
        Length = length;
    }

    /// <summary>
    /// Gets the valid payload length.
    /// </summary>
    private int Length { get; }

    /// <summary>
    /// Gets the valid payload memory.
    /// </summary>
    public ReadOnlyMemory<byte> Memory => _buffer == null ? ReadOnlyMemory<byte>.Empty : new ReadOnlyMemory<byte>(_buffer, 0, Length);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_buffer != null)
        {
            ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
        }
    }
}
