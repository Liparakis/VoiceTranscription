#include "WhisperApi.h"

#include <windows.h>

#include <stdexcept>

namespace worker {

WhisperApi::WhisperApi(const std::filesystem::path & executableDirectory) {
    SetDllDirectoryW(executableDirectory.c_str());

    const auto dllPath = executableDirectory / L"whisper.dll";
    library_.reset(LoadLibraryW(dllPath.c_str()));
    if (!library_.valid()) {
        throw std::runtime_error("Failed to load whisper.dll from the worker directory.");
    }

    contextDefaultParams_ = load<ContextDefaultParamsFn>("whisper_context_default_params");
    initFromFileWithParams_ = load<InitFromFileWithParamsFn>("whisper_init_from_file_with_params");
    fullDefaultParams_ = load<FullDefaultParamsFn>("whisper_full_default_params");
    full_ = load<FullFn>("whisper_full");
    fullNSegments_ = load<FullNSegmentsFn>("whisper_full_n_segments");
    fullGetSegmentText_ = load<FullGetSegmentTextFn>("whisper_full_get_segment_text");
    free_ = load<FreeFn>("whisper_free");
    version_ = loadOptional<VersionFn>("whisper_version");
}

whisper_context_params WhisperApi::contextDefaultParams() const {
    return contextDefaultParams_();
}

whisper_context * WhisperApi::initFromFileWithParams(const std::string & modelPath, whisper_context_params params) const {
    return initFromFileWithParams_(modelPath.c_str(), params);
}

whisper_full_params WhisperApi::fullDefaultParams(whisper_sampling_strategy strategy) const {
    return fullDefaultParams_(strategy);
}

int WhisperApi::full(whisper_context * context, whisper_full_params params, const float * samples, int sampleCount) const {
    return full_(context, params, samples, sampleCount);
}

int WhisperApi::fullNSegments(whisper_context * context) const {
    return fullNSegments_(context);
}

const char * WhisperApi::fullGetSegmentText(whisper_context * context, int index) const {
    return fullGetSegmentText_(context, index);
}

void WhisperApi::free(whisper_context * context) const {
    if (context != nullptr) {
        free_(context);
    }
}

std::string WhisperApi::version() const {
    if (version_ == nullptr) {
        return {};
    }

    const auto * value = version_();
    return value == nullptr ? std::string() : std::string(value);
}

template <typename T>
T WhisperApi::load(const char * name) const {
    auto symbol = GetProcAddress(static_cast<HMODULE>(library_.get()), name);
    if (symbol == nullptr) {
        throw std::runtime_error(std::string("Missing whisper.dll export: ") + name);
    }

    return reinterpret_cast<T>(symbol);
}

template <typename T>
T WhisperApi::loadOptional(const char * name) const {
    auto symbol = GetProcAddress(static_cast<HMODULE>(library_.get()), name);
    return reinterpret_cast<T>(symbol);
}

} // namespace worker
