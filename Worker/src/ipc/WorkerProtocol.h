#pragma once

#include <cstdint>

namespace worker {

enum class WorkerRequestKind : std::uint8_t {
    Ping = 0,
    Partial = 1,
    Final = 2,
};

enum class WorkerResponseStatus : std::uint8_t {
    Ok = 0,
    Unavailable = 1,
    Error = 2,
};

enum class WorkerBackendPreference {
    Cpu,
    Vulkan,
    Auto,
};

constexpr std::uint8_t WorkerProfilingVersion = 2;

struct WorkerProfilingData {
    WorkerRequestKind requestKind = WorkerRequestKind::Ping;
    WorkerBackendPreference backend = WorkerBackendPreference::Cpu;
    std::int32_t pcmBytes = 0;
    std::int32_t sampleRate = 0;
    std::uint8_t channels = 0;
    std::int32_t outputSampleCount = 0;
    std::int32_t readElapsedUs = 0;
    std::int32_t convertElapsedUs = 0;
    std::int32_t whisperElapsedUs = 0;
    std::int32_t textAssemblyElapsedUs = 0;
    std::int32_t responseElapsedUs = 0;
    std::int32_t totalElapsedUs = 0;
};

} // namespace worker
