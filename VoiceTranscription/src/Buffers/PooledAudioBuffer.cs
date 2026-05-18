using System;
using System.Buffers;

namespace VoiceTranscription.Buffers;

/// <summary>
/// Owns a single bounded pooled byte buffer for one active session.
/// </summary>
internal sealed class PooledAudioBuffer : IDisposable {
    private readonly byte[] _buffer;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PooledAudioBuffer"/> class.
    /// </summary>
    public PooledAudioBuffer(int capacity) {
        Capacity = capacity;
        _buffer = ArrayPool<byte>.Shared.Rent(capacity);
    }

    /// <summary>
    /// Gets the maximum buffer capacity.
    /// </summary>
    private int Capacity { get; }

    /// <summary>
    /// Gets the buffered byte count.
    /// </summary>
    private int Length { get; set; }

    /// <summary>
    /// Appends data to the buffer if there is enough remaining capacity.
    /// </summary>
    public bool TryAppend(ReadOnlySpan<byte> data) {
        if (_disposed) {
            throw new ObjectDisposedException(nameof(PooledAudioBuffer));
        }

        if (data.Length == 0) {
            return true;
        }

        if (Length > Capacity - data.Length) {
            return false;
        }

        data.CopyTo(_buffer.AsSpan(Length, data.Length));
        Length += data.Length;
        return true;
    }

    /// <summary>
    /// Returns the currently buffered data.
    /// </summary>
    public ReadOnlyMemory<byte> AsMemory() {
        return _disposed
            ? throw new ObjectDisposedException(nameof(PooledAudioBuffer))
            : new ReadOnlyMemory<byte>(_buffer, 0, Length);
    }

    /// <summary>
    /// Returns the trailing portion of the buffered data.
    /// </summary>
    public ReadOnlyMemory<byte> AsTrailingMemory(int maxLength) {
        if (_disposed) {
            throw new ObjectDisposedException(nameof(PooledAudioBuffer));
        }

        if (maxLength <= 0 || Length == 0) {
            return ReadOnlyMemory<byte>.Empty;
        }

        var actualLength = Math.Min(Length, maxLength);
        return new ReadOnlyMemory<byte>(_buffer, Length - actualLength, actualLength);
    }

    /// <summary>
    /// Clears the buffered contents while retaining the rented array.
    /// </summary>
    public void Clear() {
        if (_disposed) {
            throw new ObjectDisposedException(nameof(PooledAudioBuffer));
        }

        Length = 0;
    }

    /// <summary>
    /// Replaces the current buffer contents with the provided data.
    /// </summary>
    public void ReplaceWith(ReadOnlySpan<byte> data) {
        if (_disposed) {
            throw new ObjectDisposedException(nameof(PooledAudioBuffer));
        }

        if (data.Length > Capacity) {
            throw new ArgumentOutOfRangeException(nameof(data), "The replacement data exceeds the buffer capacity.");
        }

        data.CopyTo(_buffer);
        Length = data.Length;
    }

    /// <inheritdoc />
    public void Dispose() {
        if (_disposed) {
            return;
        }

        _disposed = true;
        ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
    }
}
