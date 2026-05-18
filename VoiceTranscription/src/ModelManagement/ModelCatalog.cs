using System;
using System.Collections.Generic;
using System.Linq;
using VoiceTranscription.Api;
using VoiceTranscription.Api.Enums;

namespace VoiceTranscription.ModelManagement;

/// <summary>
/// Provides the known local model preset catalog.
/// </summary>
internal static class ModelCatalog {
    private const string BaseDownloadUrl = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/";

    private static readonly ModelCatalogEntry[] Entries = [
        new(
            TranscriptionModelPreset.BaseQ8_0, "base-q8_0", "ggml-base-q8_0.bin", 78L * 1024 * 1024, true,
            "Recommended lower-cost multilingual option.", true, BaseDownloadUrl + "ggml-base-q8_0.bin", 10, "Low"
        ),
        new(
            TranscriptionModelPreset.Base, "base", "ggml-base.bin", 142L * 1024 * 1024, true,
            "Current multilingual quality baseline.", false, BaseDownloadUrl + "ggml-base.bin", 20, "Medium"
        ),
        new(
            TranscriptionModelPreset.Tiny, "tiny", "ggml-tiny.bin", 75L * 1024 * 1024, true,
            "Fastest multilingual fallback with the weakest quality.", false, BaseDownloadUrl + "ggml-tiny.bin", 30,
            "Very Low"
        ),
        new(
            TranscriptionModelPreset.TinyQ8_0, "tiny-q8_0", "ggml-tiny-q8_0.bin", 42L * 1024 * 1024, true,
            "Smallest practical multilingual fallback with reduced quality.", false,
            BaseDownloadUrl + "ggml-tiny-q8_0.bin", 40, "Very Low"
        ),
        new(
            TranscriptionModelPreset.SmallQ8_0, "small-q8_0", "ggml-small-q8_0.bin", 252L * 1024 * 1024, true,
            "Higher-quality multilingual option with quantization and still-usable latency.", false,
            BaseDownloadUrl + "ggml-small-q8_0.bin", 50, "Medium-High"
        ),
        new(
            TranscriptionModelPreset.Small, "small", "ggml-small.bin", 466L * 1024 * 1024, true,
            "Higher-quality multilingual option with noticeably higher CPU cost.", false,
            BaseDownloadUrl + "ggml-small.bin", 60, "High"
        ),
    ];

    /// <summary>
    /// Gets all known model entries.
    /// </summary>
    public static IReadOnlyList<ModelCatalogEntry> GetEntries() => Entries;

    /// <summary>
    /// Gets one catalog entry by preset.
    /// </summary>
    public static ModelCatalogEntry? TryGetEntry(TranscriptionModelPreset preset) {
        return Entries.FirstOrDefault(entry => entry.Preset == preset);
    }

    /// <summary>
    /// Attempts to infer a preset from one file name.
    /// </summary>
    public static TranscriptionModelPreset InferPreset(string? fileName) {
        return string.IsNullOrWhiteSpace(fileName)
            ? TranscriptionModelPreset.Custom
            : (from entry in Entries
                where string.Equals(entry.FileName, fileName, StringComparison.OrdinalIgnoreCase)
                select entry.Preset).FirstOrDefault();
    }
}
