#include "Win32Util.h"

#include <windows.h>

#include <filesystem>
#include <sstream>
#include <stdexcept>

namespace worker {

std::string narrowUtf8(const std::wstring & value) {
    if (value.empty()) {
        return {};
    }

    const auto size = WideCharToMultiByte(CP_UTF8, 0, value.c_str(), static_cast<int>(value.size()), nullptr, 0, nullptr, nullptr);
    if (size <= 0) {
        throw std::runtime_error("Failed to convert UTF-16 text to UTF-8.");
    }

    std::string result(static_cast<std::size_t>(size), '\0');
    const auto written = WideCharToMultiByte(
        CP_UTF8, 0, value.c_str(), static_cast<int>(value.size()), result.data(), size, nullptr, nullptr
    );
    if (written != size) {
        throw std::runtime_error("UTF-8 conversion returned an unexpected byte count.");
    }

    return result;
}

std::wstring executableDirectory() {
    std::wstring buffer(MAX_PATH, L'\0');
    const auto length = GetModuleFileNameW(nullptr, buffer.data(), static_cast<DWORD>(buffer.size()));
    if (length == 0 || length >= buffer.size()) {
        throw std::runtime_error("Failed to resolve the worker executable path.");
    }

    buffer.resize(length);
    return std::filesystem::path(buffer).parent_path().wstring();
}

void throwLastError(const std::string & prefix) {
    const auto error = GetLastError();
    std::ostringstream stream;
    stream << prefix << " (Win32 error " << error << ")";
    throw std::runtime_error(stream.str());
}

} // namespace worker
