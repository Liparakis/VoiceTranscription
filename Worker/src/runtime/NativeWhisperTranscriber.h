#pragma once

#include "ipc/WorkerProtocol.h"
#include "runtime/WhisperApi.h"

#include <cstdint>
#include <span>
#include <string>
#include <string_view>
#include <vector>

#include <whisper.h>

namespace worker {

class NativeWhisperTranscriber final {
public:
    NativeWhisperTranscriber(
        const WhisperApi & api,
        const std::string & modelPath,
        std::string language,
        int threadCount,
        WorkerBackendPreference backendPreference,
        bool fallbackToCpu,
        int gpuDevice
    );
    ~NativeWhisperTranscriber();

    NativeWhisperTranscriber(const NativeWhisperTranscriber &) = delete;
    NativeWhisperTranscriber & operator=(const NativeWhisperTranscriber &) = delete;

    [[nodiscard]] std::string transcribe(
        std::span<const std::uint8_t> pcm16Data,
        int sampleRate,
        std::uint8_t channels,
        WorkerProfilingData * profiling
    );
    [[nodiscard]] std::string_view backendName() const;
    [[nodiscard]] WorkerBackendPreference activeBackend() const;

private:
    [[nodiscard]] static whisper_context * initializeContext(
        const WhisperApi & api,
        const std::string & modelPath,
        WorkerBackendPreference backendPreference,
        bool fallbackToCpu,
        int gpuDevice,
        WorkerBackendPreference & activeBackend
    );
    [[nodiscard]] static whisper_context * tryInitializeContext(
        const WhisperApi & api,
        const std::string & modelPath,
        bool useGpu,
        int gpuDevice
    );
    [[nodiscard]] static whisper_full_params makeFullParams(const WhisperApi & api, const std::string & language, int threadCount);
    static void convertToFloatSamples(
        std::span<const std::uint8_t> pcm16Data,
        int sampleRate,
        std::uint8_t channels,
        std::vector<float> & samples
    );
    [[nodiscard]] static float readPcm16Sample(const std::uint8_t * sampleBytes, float pcm16Scale);
    [[nodiscard]] static std::string_view trimView(std::string_view input);

    const WhisperApi & api_;
    std::string language_;
    whisper_full_params fullParams_;
    std::vector<float> sampleBuffer_;
    WorkerBackendPreference activeBackend_ = WorkerBackendPreference::Cpu;
    whisper_context * context_ = nullptr;
};

} // namespace worker
