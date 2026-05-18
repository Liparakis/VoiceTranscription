using VoiceTranscription.Api;
using VoiceTranscription.Api.Enums;

namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Immutable snapshot describing one model option and its current local availability.
/// </summary>
internal sealed class ModelInfoSnapshot {
    /// <summary>
    /// Initializes a new instance of the <see cref="ModelInfoSnapshot"/> class.
    /// </summary>
    public ModelInfoSnapshot(
        TranscriptionModelPreset preset,
        string displayName,
        string fullPath,
        long approximateSizeBytes,
        bool isMultilingual,
        bool isAvailableLocally,
        bool isActive,
        string summary,
        bool isRecommendedLowCost,
        int sortOrder,
        string latencyProfile
    ) {
        Preset = preset;
        DisplayName = displayName;
        FullPath = fullPath;
        ApproximateSizeBytes = approximateSizeBytes;
        IsMultilingual = isMultilingual;
        IsAvailableLocally = isAvailableLocally;
        IsActive = isActive;
        Summary = summary;
        IsRecommendedLowCost = isRecommendedLowCost;
        SortOrder = sortOrder;
        LatencyProfile = latencyProfile;
    }

    public TranscriptionModelPreset Preset { get; }

    public string DisplayName { get; }

    public string FullPath { get; }

    public long ApproximateSizeBytes { get; }

    public bool IsMultilingual { get; }

    public bool IsAvailableLocally { get; }

    public bool IsActive { get; }

    public string Summary { get; }

    public bool IsRecommendedLowCost { get; }

    public int SortOrder { get; }

    public string LatencyProfile { get; }
}
