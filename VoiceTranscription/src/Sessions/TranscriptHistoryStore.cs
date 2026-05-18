using System;
using System.Threading;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Transcript;

namespace VoiceTranscription.Sessions;

/// <summary>
/// Maintains bounded copy-on-write transcript history snapshots for read-heavy consumer access.
/// </summary>
internal sealed class TranscriptHistoryStore {
    private readonly int _capacity;
    private TranscriptSessionSnapshot[] _history = Array.Empty<TranscriptSessionSnapshot>();

    /// <summary>
    /// Initializes a new instance of the <see cref="TranscriptHistoryStore"/> class.
    /// </summary>
    public TranscriptHistoryStore(int capacity) {
        _capacity = capacity;
    }

    /// <summary>
    /// Returns the current immutable history snapshot.
    /// </summary>
    public TranscriptSessionSnapshot[] GetSnapshot() => Volatile.Read(ref _history);

    /// <summary>
    /// Adds a completed session snapshot to the bounded history.
    /// </summary>
    public void Add(TranscriptSessionSnapshot snapshot) {
        var current = Volatile.Read(ref _history);
        var retainedCount = current.Length >= _capacity ? _capacity - 1 : current.Length;
        var updated = new TranscriptSessionSnapshot[retainedCount + 1];

        if (retainedCount > 0) {
            var sourceStart = current.Length - retainedCount;
            Array.Copy(current, sourceStart, updated, 0, retainedCount);
        }

        updated[retainedCount] = snapshot;
        Volatile.Write(ref _history, updated);
    }
}
