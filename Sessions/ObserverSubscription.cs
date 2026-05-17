using System;

namespace VoiceTranscription.Sessions;

/// <summary>
/// Removes an observer registration when disposed.
/// </summary>
internal sealed class ObserverSubscription : IDisposable
{
    private readonly Action _unsubscribe;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObserverSubscription"/> class.
    /// </summary>
    public ObserverSubscription(Action unsubscribe)
    {
        _unsubscribe = unsubscribe;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _unsubscribe();
    }
}
