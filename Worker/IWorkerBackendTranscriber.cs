using System;

namespace VoiceTranscription.Worker;

/// <summary>
/// Defines one worker-side transcription backend implementation.
/// </summary>
internal interface IWorkerBackendTranscriber : IDisposable
{
    /// <summary>
    /// Gets the active backend name returned to the mod process.
    /// </summary>
    string BackendName { get; }

    /// <summary>
    /// Produces one transcript for the supplied PCM payload.
    /// </summary>
    string? Transcribe(ReadOnlySpan<byte> pcm16Data, int sampleRate, byte channels);
}
