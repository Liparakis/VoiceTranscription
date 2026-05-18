namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Immutable snapshot of one background model download operation.
/// </summary>
internal sealed class ModelDownloadSnapshot {
    public ModelDownloadSnapshot(
        bool isActive,
        bool isCompleted,
        string displayName,
        string? targetPath,
        long bytesReceived,
        long? totalBytes,
        string? message
    ) {
        IsActive = isActive;
        IsCompleted = isCompleted;
        DisplayName = displayName;
        TargetPath = targetPath;
        BytesReceived = bytesReceived;
        TotalBytes = totalBytes;
        Message = message;
    }

    public bool IsActive { get; }

    public bool IsCompleted { get; }

    public string DisplayName { get; }

    public string? TargetPath { get; }

    public long BytesReceived { get; }

    public long? TotalBytes { get; }

    public string? Message { get; }
}
