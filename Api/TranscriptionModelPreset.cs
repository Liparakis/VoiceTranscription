namespace VoiceTranscription.Api;

/// <summary>
/// Identifies one known local transcription model preset.
/// </summary>
public enum TranscriptionModelPreset {
    /// <summary>
    /// A custom model path outside the known preset catalog.
    /// </summary>
    Custom = 0,

    /// <summary>
    /// Fastest multilingual fallback with the weakest quality.
    /// </summary>
    Tiny = 1,

    /// <summary>
    /// Quantized tiny multilingual fallback.
    /// </summary>
    TinyQ8_0 = 2,

    /// <summary>
    /// Quantized base multilingual option recommended for lower-cost use.
    /// </summary>
    BaseQ8_0 = 3,

    /// <summary>
    /// Current multilingual quality baseline.
    /// </summary>
    Base = 4,

    /// <summary>
    /// English-only base option.
    /// </summary>
    BaseEn = 5,

    /// <summary>
    /// Quantized small multilingual option.
    /// </summary>
    SmallQ8_0 = 6,

    /// <summary>
    /// Higher-quality multilingual option with higher cost.
    /// </summary>
    Small = 7,
}
