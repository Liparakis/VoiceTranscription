using VoiceTranscription.Api;
using VoiceTranscription.Api.Enums;

namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Describes one known transcription model preset.
/// </summary>
internal sealed class ModelCatalogEntry {
    /// <summary>
    /// Initializes a new instance of the <see cref="ModelCatalogEntry"/> class.
    /// </summary>
    public ModelCatalogEntry(
        TranscriptionModelPreset preset,
        string displayName,
        string fileName,
        long approximateSizeBytes,
        bool isMultilingual,
        string summary,
        bool isRecommendedLowCost,
        string downloadUrl,
        int sortOrder,
        string latencyProfile
    ) {
        Preset = preset;
        DisplayName = displayName;
        FileName = fileName;
        ApproximateSizeBytes = approximateSizeBytes;
        IsMultilingual = isMultilingual;
        Summary = summary;
        IsRecommendedLowCost = isRecommendedLowCost;
        DownloadUrl = downloadUrl;
        SortOrder = sortOrder;
        LatencyProfile = latencyProfile;
    }

    public TranscriptionModelPreset Preset { get; }

    public string DisplayName { get; }

    public string FileName { get; }

    public long ApproximateSizeBytes { get; }

    public bool IsMultilingual { get; }

    public string Summary { get; }

    public bool IsRecommendedLowCost { get; }

    public string DownloadUrl { get; }

    public int SortOrder { get; }

    public string LatencyProfile { get; }
}
