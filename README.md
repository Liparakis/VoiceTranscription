# VoiceTranscription

![Target: .NET Standard 2.1](https://img.shields.io/badge/target-netstandard2.1-blue)
![Language: C# / C++20](https://img.shields.io/badge/language-C%23%20%2F%20C%2B%2B20-239120)
![Platform: Windows](https://img.shields.io/badge/platform-Windows-0078D4)
![Runtime: BepInEx + SSMP VoiceChat](https://img.shields.io/badge/runtime-BepInEx%20%2B%20SSMP%20VoiceChat-6E6E6E)
![Transport: Named pipe IPC](https://img.shields.io/badge/transport-named%20pipe-555555)

VoiceTranscription is a Windows-only BepInEx plugin plus a native `whisper.cpp` worker for live voice transcription. The current adapter reads SSMP Voice Chat frames, but the pipeline itself is shaped around owned PCM16 audio frames and source metadata, so another adapter can fit if it can supply the same data.

The repository is organized around a small public API, a managed scheduling layer, and an isolated native worker process.

## Highlights

- Managed plugin and native worker are separated by a named pipe.
- Transcript state is published through events, not polling.
- Session lifecycle is explicit: started, partial, final, ended.
- Phrase routing supports exact, contains, regex, and fuzzy matching.
- Source filters can target local or remote sources and specific source ids.
- Worker status and profiling snapshots are exposed to the debug UI.
- The model catalog supports local files and downloads.
- The debug panel can manage models, worker state, and runtime settings.

## Architecture overview

```mermaid
flowchart LR
    A[Voice source adapter<br/>SSMP Voice Chat today] --> B[VoiceFrameSubscription]
    B --> C[QueuedVoiceFrame<br/>owned PCM16 copy]
    C --> D[TranscriptionWorker]
    D --> E[TranscriptionService]
    D --> F[PhraseTriggerRegistry]
    D --> G[WorkerTranscriptionProvider]
    G --> H[WorkerProcessHost]
    H --> I[Native worker process]
    I --> J[whisper.dll + ggml*.dll]
    E --> K[Downstream mods]
```

## What is this?

This repository provides a transcription pipeline for a Unity game environment that already exposes voice frames. The managed plugin captures those frames, creates transcript sessions, forwards audio to a native worker, and publishes transcript events for other mods.

## Why does it exist?

The codebase is structured to keep the gameplay-facing plugin small and predictable:

- the managed side owns sessioning, routing, and public APIs;
- the native side owns Whisper loading and inference;
- model files are treated as files that can be listed, downloaded, or removed;
- downstream mods can subscribe to events without depending on the implementation details.

## How does transcription flow through the system?

1. A voice-frame adapter raises `VoiceFrameObserved`.
2. `VoiceFrameSubscription` copies the PCM16 payload into a queued frame.
3. `TranscriptionWorker` creates or updates a session once enough speech is present.
4. Partial inference runs on a rolling window when partials are enabled.
5. Phrase triggers evaluate raw or normalized transcript text against source filters.
6. Final inference runs when the session reaches silence or max duration.
7. `TranscriptionService` publishes transcript, phrase, error, and worker-status events.

## Design principles

| Principle | Why it exists |
| --- | --- |
| Local-first | Audio is handled on the client and only the worker process leaves the managed runtime boundary. |
| Native worker isolation | Whisper startup, backend selection, and native failures stay out of the Unity process. |
| Event-driven API | Downstream mods receive session changes and matches as they happen. |
| Immutable snapshots | Session, worker, and profiling data are exposed as snapshot objects to avoid shared mutable state. |
| Low coupling | The public surface is small and the implementation stays behind internal types. |
| Predictable lifetimes | Audio frames, subscriptions, and worker resources all have explicit ownership and disposal paths. |
| Streaming-first processing | Partial results and chunk rollover are built around live audio rather than batch transcription. |
| Extensibility over specialization | The current adapter is SSMP Voice Chat, but the pipeline itself only needs equivalent frame data and source metadata. |

## How do I build it?

### Managed plugin

From the repository root:

```powershell
dotnet build .\VoiceTranscription\VoiceTranscription.csproj -c Release
```

Debug build:

```powershell
dotnet build .\VoiceTranscription\VoiceTranscription.csproj -c Debug
```

The managed project runs the worker publish script during build and copies the published worker output into the plugin output folder under `Worker\`.

### Native worker

If you only want the worker:

```powershell
powershell -ExecutionPolicy Bypass -File .\Worker\publish.ps1 -Configuration Release
```

Debug build:

```powershell
powershell -ExecutionPolicy Bypass -File .\Worker\publish.ps1 -Configuration Debug
```

The worker publish script bootstraps a pinned `whisper.cpp` release, configures a CMake/Ninja build with MSVC, enables Vulkan support, and publishes `VoiceTranscription.NativeWorker.exe` plus the required runtime DLLs.

For the full build and configuration notes, see `docs/Architecture.md` and `docs/Configuration.md`.

## How do I use it?

### 1) Obtain the service

```csharp
using VoiceTranscription.Api.Services;
using VoiceTranscription.Sessions.Interfaces;

ITranscriptionService? service = VoiceTranscriptionServices.Current;
if (service == null) {
    return;
}
```

### 2) Subscribe to events

```csharp
var subscription = service.SubscribePartials(e =>
    Logger.LogInfo($"Partial: {e.TextContext.Text}")
);
```

You can also subscribe to the full observer interface through `ITranscriptObserver` when you need the complete event surface.

### 3) Register a phrase trigger

```csharp
var route = service.RegisterPhraseTrigger(
    new PhraseTrigger(
        id: "open-map",
        phrases: new[] { "open the map", "show map" },
        matchMode: PhraseMatchMode.Contains,
        textKind: TranscriptTextKind.Normalized,
        fireOnPartial: true,
        fireOnFinal: true
    ),
    match => Logger.LogInfo($"Matched {match.TriggerId}: {match.MatchedPhrase}")
);
```

A few example plugins are included in `Examples/`.

## Repository structure

| Area | Responsibility |
| --- | --- |
| `src/Bootstrap/` | Plugin entry point and service wiring. |
| `src/Pipeline/` | Audio buffering, segmentation, and scheduling. |
| `src/Sessions/` | Transcript lifecycle and immutable session snapshots. |
| `src/Providers/` | Worker communication, worker status, and profiling. |
| `src/Triggers/` | Phrase trigger registry and matching logic. |
| `src/ModelManagement/` | Model catalog, downloads, deletion, and path resolution. |
| `src/Configuration/` | BepInEx binding and editable runtime settings. |
| `src/UI/` | Debug panel and narrow control surface for worker/model actions. |
| `src/Harness/` | Console observer for local diagnostics. |
| `src/Buffers/` | Pooled PCM storage for active sessions. |
| `src/Api/` | Public contracts, events, models, and identifiers. |
| `Worker/src/` | Native worker, IPC, platform helpers, and Whisper runtime loading. |
| `Examples/` | Minimal downstream integration samples. |

## Where do I learn more?

- `docs/Architecture.md` â€” component boundaries, flow, and worker boundary.
- `docs/API.md` â€” public API reference and usage examples.
- `docs/Configuration.md` â€” configuration groups, defaults, and model catalog.
- `Examples/` â€” reference implementations for observers and phrase routing.

## Troubleshooting

### Build

- Confirm the local `BepInEx`, `UnityEngine`, and SSMP Voice Chat references in `VoiceTranscription.csproj` point to valid assemblies on your machine.
- The native worker build requires Visual Studio Build Tools with MSVC, the Windows SDK, CMake, Ninja, and the local `whisper.cpp` bootstrap/patch setup expected by `Worker/publish.ps1`.

### Runtime

- If `VoiceTranscriptionServices.Current` is `null`, the plugin is not initialized yet or a dependency is missing.
- If frames are dropped, the queue is full and `Queue.MaxQueuedFrames` may need review.
- If partials do not appear, check `General.EnablePartialResults`, `Segmentation.PartialMinAudioMs`, and `Segmentation.PartialEmitIntervalMs`.

### Worker

- If the worker does not start, check the worker executable path, the native DLLs beside it, and the worker status snapshot.
- `Cpu`, `Vulkan`, and `Auto` behave differently; `Auto` prefers Vulkan and can fall back to CPU when allowed.
- The native worker currently expects mono PCM16 input and the sample rates handled by the transcriber.

### Models

- If a model is missing, verify `Whisper.ModelPath` and the active preset.
- If a download does not start, the model manager may already have an active download or the model may already exist locally.

### API

- If a phrase trigger does not fire, verify the trigger is registered on the current service instance, the text kind matches, and the source filter matches the source.
- If you need the full type surface, use `docs/API.md` instead of keeping the reference in the README.

## Roadmap

Architectural goals that are consistent with the current codebase:

- Cross-platform native worker
- Additional transcription providers
- Automated integration tests
- Performance benchmarking
- Documentation expansion

## Contributing

Contributions should keep the current architecture intact:

- preserve the event-driven API shape;
- keep the native worker isolated from the managed plugin;
- update XML docs and the relevant docs page when public behavior changes;
- prefer small, reviewable changes.

If you add new public surface area, include a short example in `Examples/` or the relevant `docs/` page.

## License

This repository uses the custom source-available `LICENSE` in the repository root. It allows use, modification, and redistribution, but it does not allow resale.

No warranty is provided.
