using System;
using System.Buffers;

namespace VoiceTranscription.Utilities;

/// <summary>
/// Wraps an <see cref="ArrayPool{T}"/> rented audio buffer.
/// </summary>
internal readonly struct RentedAudioBuffer : IDisposable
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
    /// Gets the valid data length.
    /// </summary>
    private int Length { get; }

    /// <summary>
    /// Gets the valid data memory.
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
