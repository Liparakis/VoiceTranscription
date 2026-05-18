#include "NativeWhisperTranscriber.h"

#include <cctype>
#include <chrono>
#include <iostream>
#include <limits>
#include <sstream>
#include <stdexcept>
#include <utility>

namespace worker {

namespace {
    
[[nodiscard]] constexpr bool wantsGpu(WorkerBackendPreference backendPreference) {
    return backendPreference == WorkerBackendPreference::Vulkan || backendPreference == WorkerBackendPreference::Auto;
}

} // namespace

NativeWhisperTranscriber::NativeWhisperTranscriber(
    const WhisperApi & api,
    const std::string & modelPath,
    std::string language,
    int threadCount,
    WorkerBackendPreference backendPreference,
    bool fallbackToCpu,
    int gpuDevice
)
    : api_(api),
      language_(std::move(language)),
      fullParams_(makeFullParams(api_, language_, threadCount)),
      context_(initializeContext(api_, modelPath, backendPreference, fallbackToCpu, gpuDevice, activeBackend_)) {
    if (context_ == nullptr) {
        throw std::runtime_error("whisper_init_from_file_with_params returned null.");
    }
}

NativeWhisperTranscriber::~NativeWhisperTranscriber() {
    api_.free(context_);
    context_ = nullptr;
}

std::string NativeWhisperTranscriber::transcribe(
    std::span<const std::uint8_t> pcm16Data,
    int sampleRate,
    std::uint8_t channels,
    WorkerProfilingData * profiling
) {
    const auto convertStartedAt = std::chrono::steady_clock::now();
    convertToFloatSamples(pcm16Data, sampleRate, channels, sampleBuffer_);
    const auto convertFinishedAt = std::chrono::steady_clock::now();

    if (sampleBuffer_.size() > static_cast<std::size_t>(std::numeric_limits<int>::max())) {
        throw std::runtime_error("PCM payload is too large for whisper_full.");
    }

    const auto whisperStartedAt = std::chrono::steady_clock::now();
    if (api_.full(context_, fullParams_, sampleBuffer_.data(), static_cast<int>(sampleBuffer_.size())) != 0) {
        throw std::runtime_error("whisper_full failed.");
    }
    const auto whisperFinishedAt = std::chrono::steady_clock::now();

    const auto textStartedAt = std::chrono::steady_clock::now();
    const auto segmentCount = api_.fullNSegments(context_);
    std::string joined;
    joined.reserve(128);
    for (int index = 0; index < segmentCount; ++index) {
        const auto * rawText = api_.fullGetSegmentText(context_, index);
        if (rawText == nullptr) {
            continue;
        }

        const auto trimmed = trimView(rawText);
        if (trimmed.empty()) {
            continue;
        }

        if (!joined.empty()) {
            joined.push_back(' ');
        }

        joined.append(trimmed.data(), trimmed.size());
    }
    const auto textFinishedAt = std::chrono::steady_clock::now();

    if (profiling != nullptr) {
        profiling->backend = activeBackend_;
        profiling->outputSampleCount = static_cast<std::int32_t>(sampleBuffer_.size());
        profiling->convertElapsedUs = static_cast<std::int32_t>(
            std::chrono::duration_cast<std::chrono::microseconds>(convertFinishedAt - convertStartedAt).count()
        );
        profiling->whisperElapsedUs = static_cast<std::int32_t>(
            std::chrono::duration_cast<std::chrono::microseconds>(whisperFinishedAt - whisperStartedAt).count()
        );
        profiling->textAssemblyElapsedUs = static_cast<std::int32_t>(
            std::chrono::duration_cast<std::chrono::microseconds>(textFinishedAt - textStartedAt).count()
        );
    }

    return joined;
}

std::string_view NativeWhisperTranscriber::backendName() const {
    switch (activeBackend_) {
        case WorkerBackendPreference::Vulkan:
            return "Vulkan";
        case WorkerBackendPreference::Auto:
            return "Vulkan";
        case WorkerBackendPreference::Cpu:
        default:
            return "CPU";
    }
}

WorkerBackendPreference NativeWhisperTranscriber::activeBackend() const {
    return activeBackend_;
}

whisper_context * NativeWhisperTranscriber::initializeContext(
    const WhisperApi & api,
    const std::string & modelPath,
    WorkerBackendPreference backendPreference,
    bool fallbackToCpu,
    int gpuDevice,
    WorkerBackendPreference & activeBackend
) {
    activeBackend = WorkerBackendPreference::Cpu;
    std::cerr
        << "Worker backend request: requested=" << static_cast<int>(backendPreference)
        << " fallbackToCpu=" << (fallbackToCpu ? "true" : "false")
        << " gpuDevice=" << gpuDevice
        << '\n';

    if (!wantsGpu(backendPreference)) {
        std::cerr << "Worker backend init: CPU requested explicitly.\n";
        return tryInitializeContext(api, modelPath, false, gpuDevice);
    }

    std::cerr << "Worker backend init: attempting Vulkan/GPU context.\n";
    if (auto * gpuContext = tryInitializeContext(api, modelPath, true, gpuDevice); gpuContext != nullptr) {
        activeBackend = WorkerBackendPreference::Vulkan;
        std::cerr << "Worker backend init: Vulkan/GPU context initialized successfully.\n";
        return gpuContext;
    }

    if (!fallbackToCpu) {
        std::cerr << "Worker backend init: Vulkan/GPU context failed and CPU fallback is disabled.\n";
        throw std::runtime_error("Failed to initialize the Vulkan Whisper backend.");
    }

    std::cerr << "Worker backend init: Vulkan/GPU context failed, attempting CPU fallback.\n";
    return tryInitializeContext(api, modelPath, false, gpuDevice);
}

whisper_context * NativeWhisperTranscriber::tryInitializeContext(
    const WhisperApi & api,
    const std::string & modelPath,
    bool useGpu,
    int gpuDevice
) {
    auto contextParams = api.contextDefaultParams();
    contextParams.use_gpu = useGpu;
    contextParams.gpu_device = gpuDevice;
    contextParams.flash_attn = useGpu;
    auto * context = api.initFromFileWithParams(modelPath, contextParams);
    std::cerr
        << "Worker backend init: initFromFileWithParams(use_gpu=" << (useGpu ? "true" : "false")
        << ", gpu_device=" << gpuDevice
        << ", flash_attn=" << (contextParams.flash_attn ? "true" : "false")
        << ") -> " << (context == nullptr ? "null" : "ok")
        << '\n';
    return context;
}

whisper_full_params NativeWhisperTranscriber::makeFullParams(
    const WhisperApi & api,
    const std::string & language,
    int threadCount
) {
    auto params = api.fullDefaultParams(WHISPER_SAMPLING_GREEDY);
    params.n_threads = threadCount;
    params.translate = false;
    params.no_context = true;
    params.no_timestamps = true;
    params.single_segment = true;
    params.print_special = false;
    params.print_progress = false;
    params.print_realtime = false;
    params.print_timestamps = false;
    params.language = language.c_str();
    return params;
}

void NativeWhisperTranscriber::convertToFloatSamples(
    std::span<const std::uint8_t> pcm16Data,
    int sampleRate,
    std::uint8_t channels,
    std::vector<float> & samples
) {
    if (channels != 1) {
        throw std::runtime_error("Only mono PCM16 audio is supported.");
    }

    if ((pcm16Data.size() % 2) != 0) {
        throw std::runtime_error("PCM16 payload length must be divisible by 2.");
    }

    constexpr float pcm16Scale = 1.0f / 32768.0f;
    const auto * input = pcm16Data.data();
    const auto sampleCount = pcm16Data.size() / 2;
    if (sampleRate == 16000) {
        samples.resize(sampleCount);
        for (std::size_t index = 0; index < sampleCount; ++index) {
            samples[index] = readPcm16Sample(input + (index * 2), pcm16Scale);
        }
        return;
    }

    if (sampleRate == 48000) {
        const auto outputCount = sampleCount / 3;
        samples.resize(outputCount);
        for (std::size_t outputIndex = 0, inputIndex = 0; outputIndex < outputCount; ++outputIndex, inputIndex += 6) {
            samples[outputIndex] = readPcm16Sample(input + inputIndex, pcm16Scale);
        }
        return;
    }

    std::ostringstream stream;
    stream << "Unsupported sample rate '" << sampleRate << "'.";
    throw std::runtime_error(stream.str());
}

float NativeWhisperTranscriber::readPcm16Sample(const std::uint8_t * sampleBytes, float pcm16Scale) {
    const std::uint16_t lo = sampleBytes[0];
    const std::uint16_t hi = sampleBytes[1];
    const auto sample = static_cast<std::int16_t>((hi << 8) | lo);
    return static_cast<float>(sample) * pcm16Scale;
}

std::string_view NativeWhisperTranscriber::trimView(std::string_view input) {
    std::size_t begin = 0;
    auto end = input.size();

    while (begin < end && std::isspace(static_cast<unsigned char>(input[begin])) != 0) {
        ++begin;
    }

    while (end > begin && std::isspace(static_cast<unsigned char>(input[end - 1])) != 0) {
        --end;
    }

    return input.substr(begin, end - begin);
}

} // namespace worker
