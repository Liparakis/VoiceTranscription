#include "config/WorkerOptions.h"
#include "ipc/WorkerServer.h"
#include "platform/Win32Util.h"
#include "runtime/WhisperApi.h"

#include <exception>
#include <iostream>

int wmain(int argc, wchar_t * argv[]) {
    try {
        const auto options = worker::parseOptions(argc, argv);
        const auto exeDirectory = worker::executableDirectory();
        const worker::WhisperApi api(exeDirectory);

        const auto version = api.version();
        if (!version.empty()) {
            std::cerr << "Loaded whisper runtime version: " << version << '\n';
        }

        return worker::runServer(options, api);
    } catch (const std::exception & exception) {
        std::cerr << exception.what() << '\n';
        return 1;
    }
}
