namespace VoiceTranscription.Api.Types {
    /// <summary>
    /// Selects the preferred transcription backend for the external worker.
    /// </summary>
    public enum TranscriptionBackend {
        /// <summary>
        /// Always use the CPU backend.
        /// </summary>
        Cpu = 0,

        /// <summary>
        /// Prefer a Vulkan backend.
        /// </summary>
        Vulkan = 1,

        /// <summary>
        /// Prefer Vulkan and fall back to CPU if it fails.
        /// </summary>
        Auto = 2,
    }
}
