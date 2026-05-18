#pragma once

#include "config/WorkerOptions.h"
#include "runtime/WhisperApi.h"

namespace worker {

int runServer(const WorkerOptions & options, const WhisperApi & api);

} // namespace worker
