#pragma once

#include <string>

namespace worker {

[[nodiscard]] std::string narrowUtf8(const std::wstring & value);
[[nodiscard]] std::wstring executableDirectory();
void throwLastError(const std::string & prefix);

} // namespace worker
