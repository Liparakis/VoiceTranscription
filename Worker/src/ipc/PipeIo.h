#pragma once

#include "WorkerProtocol.h"

#include <windows.h>

#include <cstddef>
#include <cstdint>
#include <string_view>
#include <vector>

namespace worker {

void readExactly(HANDLE pipe, void * buffer, std::size_t length);
void writeAll(HANDLE pipe, const void * buffer, std::size_t length);
[[nodiscard]] std::size_t encode7BitEncodedInt(std::uint32_t value, std::uint8_t * output);
void writeResponse(
    HANDLE pipe,
    WorkerResponseStatus status,
    std::string_view message,
    const WorkerProfilingData * profiling
);
void readAudioPayload(HANDLE pipe, int length, std::vector<std::uint8_t> & payload);

template <typename T>
[[nodiscard]] T readPrimitive(HANDLE pipe) {
    T value {};
    readExactly(pipe, &value, sizeof(T));
    return value;
}

} // namespace worker
