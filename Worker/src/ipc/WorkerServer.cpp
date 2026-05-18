#include "ipc/WorkerServer.h"

#include "ipc/PipeIo.h"
#include "ipc/WorkerProtocol.h"
#include "platform/ScopedHandle.h"
#include "platform/Win32Util.h"
#include "runtime/NativeWhisperTranscriber.h"

#include <windows.h>

#include <chrono>
#include <cstdint>
#include <iostream>
#include <span>
#include <stdexcept>
#include <string>
#include <string_view>
#include <vector>

namespace worker {

namespace {

[[nodiscard]] const char * requestKindName(WorkerRequestKind requestKind) {
    switch (requestKind) {
        case WorkerRequestKind::Ping:
            return "Ping";
        case WorkerRequestKind::Partial:
            return "Partial";
        case WorkerRequestKind::Final:
            return "Final";
        default:
            return "Unknown";
    }
}

[[nodiscard]] std::size_t estimateOutputSampleCount(std::size_t pcmBytes, int sampleRate, std::uint8_t channels) {
    if (channels != 1 || (pcmBytes % 2) != 0) {
        return 0;
    }

    const auto inputSamples = pcmBytes / 2;
    if (sampleRate == 16000) {
        return inputSamples;
    }

    if (sampleRate == 48000) {
        return inputSamples / 3;
    }

    return 0;
}

} // namespace

int runServer(const WorkerOptions & options, const WhisperApi & api) {
    const auto pipePath = makePipePath(options.pipeName);
    constexpr DWORD pipeBufferBytes = 64 * 1024;
    ScopedHandle pipe(CreateNamedPipeW(
        pipePath.c_str(),
        PIPE_ACCESS_DUPLEX,
        PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT,
        1,
        pipeBufferBytes,
        pipeBufferBytes,
        0,
        nullptr
    ));

    if (!pipe.valid()) {
        throwLastError("Failed to create the worker named pipe.");
    }

    const auto connected = ConnectNamedPipe(pipe.get(), nullptr);
    if (!connected) {
        const auto error = GetLastError();
        if (error != ERROR_PIPE_CONNECTED) {
            throwLastError("Failed to accept the worker pipe connection.");
        }
    }

    NativeWhisperTranscriber transcriber(
        api,
        narrowUtf8(options.modelPath),
        options.language,
        options.threadCount,
        options.backendPreference,
        options.fallbackToCpu,
        options.gpuDevice
    );
    std::cerr << "Worker backend active: " << transcriber.backendName() << '\n';
    std::string readyResponse = "ready|";
    readyResponse.append(transcriber.backendName());
    std::vector<std::uint8_t> payload;

    while (true) {
        try {
            const auto requestKind = static_cast<WorkerRequestKind>(readPrimitive<std::uint8_t>(pipe.get()));
            if (requestKind == WorkerRequestKind::Ping) {
                writeResponse(pipe.get(), WorkerResponseStatus::Ok, readyResponse);
                continue;
            }

            const auto sampleRate = readPrimitive<std::int32_t>(pipe.get());
            const auto channels = readPrimitive<std::uint8_t>(pipe.get());
            const auto payloadLength = readPrimitive<std::int32_t>(pipe.get());
            readAudioPayload(pipe.get(), payloadLength, payload);

            const auto startedAt = std::chrono::steady_clock::now();
            const auto transcript = transcriber.transcribe(
                std::span<const std::uint8_t>(payload.data(), payload.size()),
                sampleRate,
                channels
            );
            const auto finishedAt = std::chrono::steady_clock::now();
            const auto elapsedMs =
                std::chrono::duration_cast<std::chrono::milliseconds>(finishedAt - startedAt).count();
            const auto outputSampleCount = estimateOutputSampleCount(payload.size(), sampleRate, channels);

            std::cerr
                << "transcribe kind=" << requestKindName(requestKind)
                << " backend=" << transcriber.backendName()
                << " pcmBytes=" << payload.size()
                << " sampleRate=" << sampleRate
                << " channels=" << static_cast<int>(channels);
            if (outputSampleCount != 0) {
                std::cerr << " outputSamples=" << outputSampleCount;
            }

            std::cerr
                << " elapsedMs=" << elapsedMs
                << " textBytes=" << transcript.size()
                << '\n';

            writeResponse(pipe.get(), WorkerResponseStatus::Ok, transcript);
        } catch (const std::runtime_error & exception) {
            if (std::string_view(exception.what()) == "PIPE_CLOSED") {
                return 0;
            }

            writeResponse(pipe.get(), WorkerResponseStatus::Error, exception.what());
        }
    }
}

} // namespace worker
