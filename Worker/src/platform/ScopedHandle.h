#pragma once

#include <windows.h>

#include <utility>

namespace worker {

class ScopedHandle {
public:
    ScopedHandle() = default;
    explicit ScopedHandle(HANDLE handle) : handle_(handle) {}

    ScopedHandle(const ScopedHandle &) = delete;
    ScopedHandle & operator=(const ScopedHandle &) = delete;

    ScopedHandle(ScopedHandle && other) noexcept : handle_(std::exchange(other.handle_, INVALID_HANDLE_VALUE)) {}

    ScopedHandle & operator=(ScopedHandle && other) noexcept {
        if (this != &other) {
            reset();
            handle_ = std::exchange(other.handle_, INVALID_HANDLE_VALUE);
        }
        return *this;
    }

    ~ScopedHandle() {
        reset();
    }

    [[nodiscard]] HANDLE get() const {
        return handle_;
    }

    [[nodiscard]] bool valid() const {
        return handle_ != INVALID_HANDLE_VALUE && handle_ != nullptr;
    }

    void reset(HANDLE next = INVALID_HANDLE_VALUE) {
        if (valid()) {
            CloseHandle(handle_);
        }
        handle_ = next;
    }

private:
    HANDLE handle_ = INVALID_HANDLE_VALUE;
};

} // namespace worker
