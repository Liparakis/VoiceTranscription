using System;
using System.Buffers;
using SsmpVoiceChat.Common;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Types;

namespace VoiceTranscription.Pipeline;

/// <summary>
/// Represents an owned copy of one voice frame that can safely outlive the source callback.
/// </summary>
internal sealed class QueuedVoiceFrame : IDisposable {
    private readonly byte[] _buffer;
    private bool _disposed;

    private QueuedVoiceFrame(
        byte[] buffer,
        int length,
        TranscriptionSource transcriptionSource,
        TranscriptionSourceContext sourceContext,
        bool hasSpeech,
        int sampleRate,
        byte channels,
        int frameDurationMs,
        DateTime receivedAtUtc
    ) {
        _buffer = buffer;
        Length = length;
        Source = transcriptionSource;
        SourceContext = sourceContext;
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
    /// Gets the public transcription source kind for this frame.
    /// </summary>
    public TranscriptionSource Source { get; }

    /// <summary>
    /// Gets the structured source context for this frame.
    /// </summary>
    public TranscriptionSourceContext SourceContext { get; }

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
    public static bool TryCreate(VoiceFrameEventArgs eventArgs, out QueuedVoiceFrame? frame) {
        frame = null;

        if (eventArgs.Pcm16Data.IsEmpty) {
            return false;
        }

        if (!TryMapSource(eventArgs, out var transcriptionSource, out var sourceContext)) {
            return false;
        }

        var length = eventArgs.Pcm16Data.Length;
        var buffer = ArrayPool<byte>.Shared.Rent(length);
        eventArgs.Pcm16Data.Span.CopyTo(buffer.AsSpan(0, length));
        frame = new QueuedVoiceFrame(
            buffer,
            length,
            transcriptionSource,
            sourceContext,
            eventArgs.HasSpeech,
            eventArgs.SampleRate,
            eventArgs.Channels,
            eventArgs.FrameDurationMs,
            DateTime.UtcNow
        );
        return true;
    }

    private static bool TryMapSource(
        VoiceFrameEventArgs eventArgs,
        out TranscriptionSource transcriptionSource,
        out TranscriptionSourceContext sourceContext
    ) {
        switch (eventArgs.Source) {
            case VoiceFrameSource.LocalMicrophone:
                transcriptionSource = TranscriptionSource.LocalMicrophone;
                sourceContext = new TranscriptionSourceContext(
                    TranscriptionSourceKind.LocalMicrophone,
                    "local-microphone",
                    "LocalMicrophone",
                    isLocal: true
                );
                return true;

            case VoiceFrameSource.ClientReceived:
                transcriptionSource = TranscriptionSource.ClientReceived;
                sourceContext = new TranscriptionSourceContext(
                    TranscriptionSourceKind.Remote,
                    eventArgs.PlayerId.HasValue ? $"remote-player-{eventArgs.PlayerId.Value}" : "remote-client",
                    eventArgs.PlayerId.HasValue ? $"RemotePlayer:{eventArgs.PlayerId.Value}" : "RemotePlayer",
                    isLocal: false,
                    speakerId: eventArgs.PlayerId?.ToString()
                );
                return true;

            case VoiceFrameSource.ServerReceived:
                transcriptionSource = TranscriptionSource.ServerReceived;
                sourceContext = new TranscriptionSourceContext(
                    TranscriptionSourceKind.Remote,
                    eventArgs.PlayerId.HasValue ? $"server-player-{eventArgs.PlayerId.Value}" : "remote-server",
                    eventArgs.PlayerId.HasValue ? $"ServerPlayer:{eventArgs.PlayerId.Value}" : "ServerReceived",
                    isLocal: false,
                    speakerId: eventArgs.PlayerId?.ToString()
                );
                return true;

            default:
                transcriptionSource = default;
                sourceContext = null!;
                return false;
        }
    }

    /// <summary>
    /// Returns the owned frame bytes.
    /// </summary>
    public ReadOnlySpan<byte> AsSpan() => _buffer.AsSpan(0, Length);

    /// <inheritdoc />
    public void Dispose() {
        if (_disposed) {
            return;
        }

        _disposed = true;
        ArrayPool<byte>.Shared.Return(_buffer, clearArray: true);
    }
}
