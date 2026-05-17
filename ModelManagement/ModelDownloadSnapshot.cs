using VoiceTranscription.Api;

namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Immutable snapshot of one background model download operation.
/// </summary>
internal sealed class ModelDownloadSnapshot {
    public ModelDownloadSnapshot(
        bool isActive,
        bool isCompleted,
        TranscriptionModelPreset? preset,
        string displayName,
        long bytesReceived,
        long? totalBytes,
        string? message
    ) {
        IsActive = isActive;
        IsCompleted = isCompleted;
        Preset = preset;
        DisplayName = displayName;
        BytesReceived = bytesReceived;
        TotalBytes = totalBytes;
        Message = message;
    }

    public bool IsActive { get; }

    public bool IsCompleted { get; }

    public TranscriptionModelPreset? Preset { get; }

    public string DisplayName { get; }

    public long BytesReceived { get; }

    public long? TotalBytes { get; }

    public string? Message { get; }
}
