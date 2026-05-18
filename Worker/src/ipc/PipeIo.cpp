#include "ipc/PipeIo.h"

#include "platform/Win32Util.h"

#include <array>
#include <stdexcept>

namespace worker {

namespace {

void writeProfilingData(HANDLE pipe, const WorkerProfilingData & profiling) {
    const auto requestKind = static_cast<std::uint8_t>(profiling.requestKind);
    const auto backend = static_cast<std::int32_t>(profiling.backend);
    writeAll(pipe, &requestKind, sizeof(requestKind));
    writeAll(pipe, &backend, sizeof(backend));
    writeAll(pipe, &profiling.pcmBytes, sizeof(profiling.pcmBytes));
    writeAll(pipe, &profiling.sampleRate, sizeof(profiling.sampleRate));
    writeAll(pipe, &profiling.channels, sizeof(profiling.channels));
    writeAll(pipe, &profiling.outputSampleCount, sizeof(profiling.outputSampleCount));
    writeAll(pipe, &profiling.readElapsedUs, sizeof(profiling.readElapsedUs));
    writeAll(pipe, &profiling.convertElapsedUs, sizeof(profiling.convertElapsedUs));
    writeAll(pipe, &profiling.whisperElapsedUs, sizeof(profiling.whisperElapsedUs));
    writeAll(pipe, &profiling.textAssemblyElapsedUs, sizeof(profiling.textAssemblyElapsedUs));
    writeAll(pipe, &profiling.responseElapsedUs, sizeof(profiling.responseElapsedUs));
    writeAll(pipe, &profiling.totalElapsedUs, sizeof(profiling.totalElapsedUs));
}

} // namespace

void readExactly(HANDLE pipe, void * buffer, std::size_t length) {
    auto * cursor = static_cast<std::byte *>(buffer);
    std::size_t totalRead = 0;
    while (totalRead < length) {
        DWORD bytesRead = 0;
        const auto success = ReadFile(pipe, cursor + totalRead, static_cast<DWORD>(length - totalRead), &bytesRead, nullptr);
        if (!success) {
            const auto error = GetLastError();
            if (error == ERROR_BROKEN_PIPE) {
                throw std::runtime_error("PIPE_CLOSED");
            }

            throwLastError("Failed to read from the worker pipe.");
        }

        if (bytesRead == 0) {
            throw std::runtime_error("PIPE_CLOSED");
        }

        totalRead += bytesRead;
    }
}

void writeAll(HANDLE pipe, const void * buffer, std::size_t length) {
    const auto * cursor = static_cast<const std::byte *>(buffer);
    std::size_t totalWritten = 0;
    while (totalWritten < length) {
        DWORD bytesWritten = 0;
        const auto success = WriteFile(pipe, cursor + totalWritten, static_cast<DWORD>(length - totalWritten), &bytesWritten, nullptr);
        if (!success) {
            throwLastError("Failed to write to the worker pipe.");
        }

        totalWritten += bytesWritten;
    }
}

std::size_t encode7BitEncodedInt(std::uint32_t value, std::uint8_t * output) {
    std::size_t count = 0;
    do {
        auto byte = static_cast<std::uint8_t>(value & 0x7F);
        value >>= 7;
        if (value != 0) {
            byte |= 0x80;
        }

        output[count++] = byte;
    } while (value != 0);

    return count;
}

void writeResponse(
    HANDLE pipe,
    WorkerResponseStatus status,
    std::string_view message,
    const WorkerProfilingData * profiling
) {
    std::array<std::uint8_t, 6> header {};
    header[0] = static_cast<std::uint8_t>(status);
    const auto lengthBytes = encode7BitEncodedInt(static_cast<std::uint32_t>(message.size()), header.data() + 1);

    writeAll(pipe, header.data(), 1 + lengthBytes);
    if (!message.empty()) {
        writeAll(pipe, message.data(), message.size());
    }

    const auto hasProfiling = static_cast<std::uint8_t>(profiling != nullptr ? 1 : 0);
    writeAll(pipe, &hasProfiling, sizeof(hasProfiling));
    if (profiling != nullptr) {
        const auto version = WorkerProfilingVersion;
        writeAll(pipe, &version, sizeof(version));
        writeProfilingData(pipe, *profiling);
    }

    FlushFileBuffers(pipe);
}

void readAudioPayload(HANDLE pipe, int length, std::vector<std::uint8_t> & payload) {
    if (length < 0) {
        throw std::runtime_error("Negative PCM payload lengths are invalid.");
    }

    payload.resize(static_cast<std::size_t>(length));
    if (!payload.empty()) {
        readExactly(pipe, payload.data(), payload.size());
    }
}

} // namespace worker
