# Configuration

This page documents the BepInEx configuration groups used by the plugin. The debug panel edits the same settings at runtime.

## General

| Key | Default | Notes |
| --- | --- | --- |
| `General.Enabled` | `true` | Enables local microphone transcription. |
| `General.EnablePartialResults` | `true` | Enables partial transcript attempts during active utterances. |
| `General.Language` | `en-US` | Language tag forwarded to the native worker. |

## Whisper

| Key | Default | Notes |
| --- | --- | --- |
| `Whisper.ModelPreset` | `Base` | Selects one preset from the local model catalog. |
| `Whisper.ModelPath` | `Models\ggml-base.bin` | Custom or preset-backed model path relative to the plugin folder or absolute. |

### Model catalog

| Preset | File | Approx. size | Latency profile |
| --- | --- | ---: | --- |
| `BaseQ8_0` | `ggml-base-q8_0.bin` | 78 MiB | Low |
| `Base` | `ggml-base.bin` | 142 MiB | Medium |
| `Tiny` | `ggml-tiny.bin` | 75 MiB | Very Low |
| `TinyQ8_0` | `ggml-tiny-q8_0.bin` | 42 MiB | Very Low |
| `SmallQ8_0` | `ggml-small-q8_0.bin` | 252 MiB | Medium-High |
| `Small` | `ggml-small.bin` | 466 MiB | High |

The configured preset is resolved through `ModelCatalog`. If the configured preset is `Custom`, the path is used directly. Otherwise the preset maps to a known catalog file.

## Worker

| Key | Default | Notes |
| --- | --- | --- |
| `Worker.ExecutablePath` | `Worker\VoiceTranscription.NativeWorker.exe` | Path to the worker executable. A legacy `Worker\VoiceTranscription.Worker.exe` value is normalized to the new name on load. |
| `Worker.Backend` | `Cpu` | Preferred backend: `Cpu`, `Vulkan`, or `Auto`. |
| `Worker.FallbackToCpu` | `true` | Allows a CPU fallback if Vulkan cannot start. |
| `Worker.AutoRestart` | `true` | Allows one bounded restart attempt after a runtime failure. |
| `Worker.ThreadCount` | `2` | Whisper thread count used by the worker. |
| `Worker.StartupTimeoutMs` | `10000` | Time to wait for the pipe connection. |
| `Worker.RequestTimeoutMs` | `3000` | Time budget for each request. |

## Segmentation

| Key | Default | Notes |
| --- | --- | --- |
| `Segmentation.SilenceFinalizeMs` | `350` | Trailing silence needed to finalize a session. |
| `Segmentation.MaxUtteranceMs` | `15000` | Maximum session duration before forced finalization. |
| `Segmentation.PartialMinAudioMs` | `500` | Minimum buffered speech required before partial inference. |
| `Segmentation.PartialWindowMs` | `1200` | Rolling audio window used for partial requests. |
| `Segmentation.PartialEmitIntervalMs` | `800` | Minimum interval between partial attempts. |
| `Segmentation.MinSpeechFramesBeforeSession` | `4` | Speech frames required before a session becomes visible. |

## History and queue

| Key | Default | Notes |
| --- | --- | --- |
| `History.MaxHistorySessions` | `50` | Number of completed sessions retained in memory. |
| `Queue.MaxQueuedFrames` | `1024` | Bounded queue size for owned voice frames. |

## Debug

| Key | Default | Notes |
| --- | --- | --- |
| `Debug.EnableConsoleHarness` | `false` | Logs transcript activity to the BepInEx console. |
| `Debug.EnableSchedulingDiagnostics` | `false` | Enables additional scheduling logs in the worker path. |

## Path handling

- `Whisper.ModelPath` can be absolute or relative.
- `Worker.ExecutablePath` can be absolute or relative.
- `ModelManager` resolves relative paths against the plugin assembly directory.
- `Worker.ExecutablePath` accepts an older `Worker\VoiceTranscription.Worker.exe` value and rewrites it to `Worker\VoiceTranscription.NativeWorker.exe`.

## Runtime notes

Some settings are consumed immediately by the current worker instance, while others are effectively persisted for the next restart. The debug panel reflects the same configuration store that is written to disk by the plugin.

## Related code

- Configuration binding: `src/Configuration/TranscriptionConfigStore.cs`
- Immutable snapshot: `src/Api/Config/TranscriptionConfig.cs`
- Runtime UI snapshot: `src/Configuration/UiEditableTranscriptionSettings.cs`

