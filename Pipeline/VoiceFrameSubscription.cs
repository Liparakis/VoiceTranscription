using System;
using BepInEx.Logging;
using SsmpVoiceChat.Common;
using VoiceTranscription.Api;
using VoiceTranscription.Sessions;

namespace VoiceTranscription.Pipeline;

/// <summary>
/// Subscribes to the upstream voice-frame event and enqueues owned frame copies for background processing.
/// </summary>
internal sealed class VoiceFrameSubscription : IDisposable
{
    private readonly TranscriptionWorker _worker;
    private readonly TranscriptionConfig _config;
    private readonly TranscriptionService _service;
    private readonly ManualLogSource _logger;
    private bool _started;

    /// <summary>
    /// Initializes a new instance of the <see cref="VoiceFrameSubscription"/> class.
    /// </summary>
    public VoiceFrameSubscription(
        TranscriptionWorker worker,
        TranscriptionConfig config,
        TranscriptionService service,
        ManualLogSource logger)
    {
        _worker = worker;
        _config = config;
        _service = service;
        _logger = logger;
    }

    /// <summary>
    /// Starts observing the upstream voice-frame event stream.
    /// </summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        VoiceChatEvents.VoiceFrameObserved += OnVoiceFrameObserved;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        VoiceChatEvents.VoiceFrameObserved -= OnVoiceFrameObserved;
    }

    private void OnVoiceFrameObserved(object? sender, VoiceFrameEventArgs eventArgs)
    {
        if (!_config.Enabled || !_service.IsAvailable)
        {
            return;
        }

        if (!QueuedVoiceFrame.TryCreate(eventArgs, out var frame) || frame == null)
        {
            return;
        }

        if (_worker.TryEnqueue(frame))
        {
            return;
        }

        frame.Dispose();
        _logger.LogWarning("Dropped a local microphone frame because the transcription queue is full.");
        _service.PublishError("Dropped a local microphone frame because the transcription queue is full.");
    }
}
