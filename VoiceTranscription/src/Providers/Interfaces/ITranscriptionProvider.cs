using System;
using System.Threading;
using System.Threading.Tasks;

namespace VoiceTranscription.Providers.Interfaces;

/// <summary>
/// Defines the local provider used by the background transcription worker.
/// </summary>
internal interface ITranscriptionProvider : IDisposable {
    /// <summary>
    /// Gets a value indicating whether the provider can currently transcribe audio.
    /// </summary>
    bool CanTranscribe { get; }

    /// <summary>
    /// Gets the reason the provider is unavailable, if known.
    /// </summary>
    string? UnavailableReason { get; }

    /// <summary>
    /// Initializes the provider.
    /// </summary>
    void Initialize();

    /// <summary>
    /// Attempts to produce a partial transcript for the supplied PCM audio.
    /// </summary>
    ValueTask<string?> TranscribePartialAsync(
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Attempts to produce a final transcript for the supplied PCM audio.
    /// </summary>
    ValueTask<string?> TranscribeFinalAsync(
        ReadOnlyMemory<byte> pcm16Data,
        int sampleRate,
        byte channels,
        CancellationToken cancellationToken
    );
}
