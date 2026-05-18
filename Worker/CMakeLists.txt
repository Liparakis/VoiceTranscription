cmake_minimum_required(VERSION 3.20)

project(VoiceTranscriptionNativeWorker LANGUAGES CXX)

file(GLOB_RECURSE NATIVE_WORKER_SOURCES CONFIGURE_DEPENDS
    "${CMAKE_CURRENT_SOURCE_DIR}/src/*.cpp"
    "${CMAKE_CURRENT_SOURCE_DIR}/src/*.h"
)

add_executable(VoiceTranscription.NativeWorker ${NATIVE_WORKER_SOURCES})

target_compile_features(VoiceTranscription.NativeWorker PRIVATE cxx_std_20)
target_compile_definitions(VoiceTranscription.NativeWorker PRIVATE UNICODE _UNICODE WIN32_LEAN_AND_MEAN NOMINMAX)
target_include_directories(VoiceTranscription.NativeWorker PRIVATE src)

if (MSVC)
    target_compile_options(VoiceTranscription.NativeWorker PRIVATE /W4 /EHsc /permissive-)
endif()
