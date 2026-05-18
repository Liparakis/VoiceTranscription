#pragma once

#include "platform/ScopedHandle.h"

#include <filesystem>
#include <string>

#include <whisper.h>

namespace worker {

class WhisperApi final {
public:
    explicit WhisperApi(const std::filesystem::path & executableDirectory);

    WhisperApi(const WhisperApi &) = delete;
    WhisperApi & operator=(const WhisperApi &) = delete;

    [[nodiscard]] whisper_context_params contextDefaultParams() const;
    [[nodiscard]] whisper_context * initFromFileWithParams(const std::string & modelPath, whisper_context_params params) const;
    [[nodiscard]] whisper_full_params fullDefaultParams(whisper_sampling_strategy strategy) const;
    [[nodiscard]] int full(whisper_context * context, whisper_full_params params, const float * samples, int sampleCount) const;
    [[nodiscard]] int fullNSegments(whisper_context * context) const;
    [[nodiscard]] const char * fullGetSegmentText(whisper_context * context, int index) const;
    void free(whisper_context * context) const;
    [[nodiscard]] std::string version() const;

private:
    template <typename T>
    [[nodiscard]] T load(const char * name) const;

    template <typename T>
    [[nodiscard]] T loadOptional(const char * name) const;

    using ContextDefaultParamsFn = whisper_context_params (*)();
    using InitFromFileWithParamsFn = whisper_context * (*)(const char * pathModel, whisper_context_params params);
    using FullDefaultParamsFn = whisper_full_params (*)(whisper_sampling_strategy strategy);
    using FullFn = int (*)(whisper_context * context, whisper_full_params params, const float * samples, int sampleCount);
    using FullNSegmentsFn = int (*)(whisper_context * context);
    using FullGetSegmentTextFn = const char * (*)(whisper_context * context, int segmentIndex);
    using FreeFn = void (*)(whisper_context * context);
    using VersionFn = const char * (*)();

    ScopedHandle library_;
    ContextDefaultParamsFn contextDefaultParams_ = nullptr;
    InitFromFileWithParamsFn initFromFileWithParams_ = nullptr;
    FullDefaultParamsFn fullDefaultParams_ = nullptr;
    FullFn full_ = nullptr;
    FullNSegmentsFn fullNSegments_ = nullptr;
    FullGetSegmentTextFn fullGetSegmentText_ = nullptr;
    FreeFn free_ = nullptr;
    VersionFn version_ = nullptr;
};

} // namespace worker
