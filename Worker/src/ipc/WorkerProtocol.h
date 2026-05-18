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

} // namespace worker
