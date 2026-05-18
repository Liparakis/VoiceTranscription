#include "config/WorkerOptions.h"

#include "platform/Win32Util.h"

#include <windows.h>

#include <algorithm>
#include <cctype>
#include <optional>
#include <stdexcept>
#include <string>
#include <utility>

namespace worker {

namespace {

[[nodiscard]] std::string lowercase(std::string value) {
    std::transform(value.begin(), value.end(), value.begin(), [](unsigned char c) {
        return static_cast<char>(std::tolower(c));
    });
    return value;
}

[[nodiscard]] std::string resolveLanguage(std::string configuredLanguage) {
    if (configuredLanguage.empty()) {
        return "en";
    }

    configuredLanguage = lowercase(std::move(configuredLanguage));
    const auto separator = configuredLanguage.find_first_of("-_");
    if (separator != std::string::npos && separator > 0) {
        configuredLanguage.resize(separator);
    }

    return configuredLanguage.empty() ? "en" : configuredLanguage;
}

void ensureReadableFile(const std::wstring & path) {
    const auto attributes = GetFileAttributesW(path.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & FILE_ATTRIBUTE_DIRECTORY) != 0) {
        throw std::runtime_error("The configured Whisper model asset does not exist.");
    }
}

[[nodiscard]] WorkerBackendPreference parseBackend(const std::wstring & value) {
    auto narrow = lowercase(narrowUtf8(value));
    if (narrow == "cpu") {
        return WorkerBackendPreference::Cpu;
    }

    if (narrow == "vulkan") {
        return WorkerBackendPreference::Vulkan;
    }

    if (narrow == "auto") {
        return WorkerBackendPreference::Auto;
    }

    throw std::runtime_error("Unknown worker backend.");
}

[[nodiscard]] bool parseBool(const std::wstring & value) {
    const auto narrow = lowercase(narrowUtf8(value));
    if (narrow == "true") {
        return true;
    }

    if (narrow == "false") {
        return false;
    }

    throw std::runtime_error("Expected a boolean argument value.");
}

[[nodiscard]] int parsePositiveInt(const std::wstring & value) {
    const auto parsed = std::stoi(value);
    if (parsed <= 0) {
        throw std::runtime_error("Expected a positive integer argument value.");
    }

    return parsed;
}

[[nodiscard]] int parseNonNegativeInt(const std::wstring & value) {
    const auto parsed = std::stoi(value);
    if (parsed < 0) {
        throw std::runtime_error("Expected a non-negative integer argument value.");
    }

    return parsed;
}

} // namespace

std::wstring makePipePath(const std::wstring & pipeName) {
    return L"\\\\.\\pipe\\" + pipeName;
}

WorkerOptions parseOptions(int argc, wchar_t * argv[]) {
    std::optional<std::wstring> pipeName;
    std::optional<std::wstring> modelPath;
    std::optional<std::wstring> language;
    int threadCount = 2;
    int gpuDevice = 0;
    auto backendPreference = WorkerBackendPreference::Cpu;
    bool fallbackToCpu = true;

    if (((argc - 1) % 2) != 0) {
        throw std::runtime_error("Worker arguments must be supplied as --name value pairs.");
    }

    for (int index = 1; index < argc; index += 2) {
        const std::wstring optionName = argv[index];
        const std::wstring optionValue = argv[index + 1];

        if (optionName == L"--pipe-name") {
            pipeName = optionValue;
        } else if (optionName == L"--model-path") {
            modelPath = optionValue;
        } else if (optionName == L"--language") {
            language = optionValue;
        } else if (optionName == L"--threads") {
            threadCount = parsePositiveInt(optionValue);
        } else if (optionName == L"--backend") {
            backendPreference = parseBackend(optionValue);
        } else if (optionName == L"--gpu-device") {
            gpuDevice = parseNonNegativeInt(optionValue);
        } else if (optionName == L"--fallback-to-cpu") {
            fallbackToCpu = parseBool(optionValue);
        } else {
            throw std::runtime_error("Unknown worker argument.");
        }
    }

    if (!pipeName.has_value() || pipeName->empty()) {
        throw std::runtime_error("The worker requires a --pipe-name value.");
    }

    if (!modelPath.has_value() || modelPath->empty()) {
        throw std::runtime_error("The worker requires a --model-path value.");
    }

    ensureReadableFile(*modelPath);

    return WorkerOptions{
        .pipeName = *pipeName,
        .modelPath = *modelPath,
        .language = resolveLanguage(language.has_value() ? narrowUtf8(*language) : std::string("en")),
        .threadCount = threadCount,
        .gpuDevice = gpuDevice,
        .backendPreference = backendPreference,
        .fallbackToCpu = fallbackToCpu,
    };
}

} // namespace worker
