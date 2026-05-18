#pragma once

#include "ipc/WorkerProtocol.h"

#include <string>

namespace worker {

struct WorkerOptions {
    std::wstring pipeName;
    std::wstring modelPath;
    std::string language;
    int threadCount = 2;
    int gpuDevice = 0;
    WorkerBackendPreference backendPreference = WorkerBackendPreference::Cpu;
    bool fallbackToCpu = true;
};

[[nodiscard]] WorkerOptions parseOptions(int argc, wchar_t * argv[]);
[[nodiscard]] std::wstring makePipePath(const std::wstring & pipeName);

} // namespace worker
