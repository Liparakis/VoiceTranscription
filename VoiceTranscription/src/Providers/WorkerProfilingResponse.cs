using VoiceTranscription.Api;
using VoiceTranscription.Api.Models;
using VoiceTranscription.Api.Models.Worker;
using VoiceTranscription.Protocol;

namespace VoiceTranscription.Providers;

/// <summary>
/// Holds one worker pipe response plus any optional profiling sample payload.
/// </summary>
internal sealed class WorkerProfilingResponse {
    public WorkerProfilingResponse(
        WorkerResponseStatus status,
        string message,
        WorkerRequestProfilingSample? profilingSample
    ) {
        Status = status;
        Message = message;
        ProfilingSample = profilingSample;
    }

    public WorkerResponseStatus Status { get; }

    public string Message { get; }

    public WorkerRequestProfilingSample? ProfilingSample { get; }
}
