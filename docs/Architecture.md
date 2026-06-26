# Architecture

This document explains the component boundaries and runtime flow of the repository. The README is the onboarding guide; this page is the deeper implementation map.

## Component boundaries

| Area | Responsibility | Key code |
| --- | --- | --- |
| Bootstrap | Plugin entry point, service wiring, lifetime ownership | `src/Bootstrap/VoiceTranscriptionPlugin.cs` |
| Pipeline | Voice-frame buffering, session scheduling, partial/final orchestration | `src/Pipeline/` |
| Sessions | Transcript lifecycle, observer dispatch, immutable snapshots | `src/Sessions/` |
| Providers | Worker communication, worker state, profiling, process ownership | `src/Providers/` |
| Triggers | Phrase registration, matching, and source filtering | `src/Triggers/` and `src/Api/Triggers/` |
| Model management | Model catalog, availability checks, downloads, deletion | `src/ModelManagement/` |
| Configuration | BepInEx binding and immutable snapshots | `src/Configuration/` and `src/Api/Config/` |
| UI | Debug panel and narrow control surface for worker/model actions | `src/UI/` |
| Harness | Console observer used for local diagnostics | `src/Harness/` |
| Native worker | Whisper loading, IPC server, audio conversion, inference | `Worker/src/` |

## High-level runtime layout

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

The architecture is intentionally source-shaped rather than SSMP-shaped. The current adapter is SSMP Voice Chat, but the pipeline itself only depends on owned PCM16 audio frames plus source metadata.

## Transcription request path

```mermaid
sequenceDiagram
    participant S as Voice source adapter
    participant V as VoiceFrameSubscription
    participant W as TranscriptionWorker
    participant P as WorkerTranscriptionProvider
    participant H as WorkerProcessHost
    participant N as Native worker process
    participant T as TranscriptionService

    S->>V: VoiceFrameObserved
    V->>W: enqueue owned frame
    W->>W: classify session / cadence
    W->>P: Partial or Final request
    P->>H: send request over named pipe
    H->>N: PCM16 payload + metadata
    N-->>H: status + message + optional profiling
    H-->>P: response
    P-->>W: transcript text / worker status
    W->>T: publish session and transcript events
```

## Native worker boundary

The managed plugin owns the gameplay-facing logic. The native worker owns Whisper and its runtime dependencies.

The split exists so that:

- Whisper startup and backend selection do not block the Unity thread.
- native failures stay isolated from the managed plugin.
- request timeouts can be enforced independently of the game loop.
- worker restarts can be bounded and explicit.

The managed side speaks to the worker through a named pipe. Requests are serialized by `WorkerTranscriptionProvider`, and the worker process is started and tracked by `WorkerProcessHost`.

## Runtime behavior that matters to contributors

- `QueuedVoiceFrame` copies audio into pooled memory so upstream callbacks can return immediately.
- `TranscriptionWorker` is the single scheduler for session creation, partial requests, finalization, and phrase routing.
- `TranscriptionService` dispatches observer callbacks and keeps immutable snapshots for consumers.
- `PhraseTriggerRegistry` evaluates phrase triggers against raw or normalized text and applies source filters.
- `WorkerTranscriptionProvider` owns the worker status snapshot and the request timeout boundary.
- `ModelManager` resolves model paths, tracks local availability, and handles downloads and deletion.

## Data model notes

- Transcript state is exposed as immutable snapshots rather than mutable shared objects.
- `TranscriptionSourceContext` is adapter-defined; it carries the source kind, source id, display label, and optional speaker id.
- Worker status is represented as `WorkerStatusSnapshot`, including lifecycle state, requested and actual backend, and recent latency values.
- Profiling data is aggregated in memory and exposed as snapshot objects for the debug panel.

## Where to look next

- Public API: `docs/API.md`
- Configuration: `docs/Configuration.md`
- Examples: `Examples/CallbackSubscriptionExamplePlugin.cs`, `Examples/FullObserverExamplePlugin.cs`, `Examples/PhraseRoutingExamplePlugin.cs`

