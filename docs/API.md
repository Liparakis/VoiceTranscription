# Public API

This page documents the public surface that downstream mods should use. The README only shows the minimum needed to get started.

## Getting the service

```csharp
using VoiceTranscription.Api.Services;
using VoiceTranscription.Sessions.Interfaces;

ITranscriptionService? service = VoiceTranscriptionServices.Current;
if (service == null) {
    return;
}
```

`VoiceTranscriptionServices.Current` is the service locator entry point exposed by the plugin. `TryGetCurrent` is available when you want a null-safe lookup pattern.

## Subscribing to events

You can subscribe either with the full observer interface or with narrow callback helpers.

```csharp
using BepInEx;
using VoiceTranscription.Api.Events;
using VoiceTranscription.Api.Interfaces;
using VoiceTranscription.Api.Services;

[BepInPlugin("example.voice-transcription.observer", "Observer Example", "0.1.0")]
public sealed class ObserverExamplePlugin : BaseUnityPlugin, ITranscriptObserver {
    private IDisposable? _subscription;

    private void Awake() {
        var service = VoiceTranscriptionServices.Current;
        if (service == null) {
            return;
        }

        _subscription = service.Subscribe(this);
    }

    private void OnDestroy() => _subscription?.Dispose();

    public void OnSessionStarted(TranscriptSessionStartedEvent eventArgs) { }
    public void OnPartialResult(TranscriptPartialEvent eventArgs) { }
    public void OnFinalResult(TranscriptFinalEvent eventArgs) { }
    public void OnSessionEnded(TranscriptSessionEndedEvent eventArgs) { }
    public void OnPhraseMatched(PhraseMatchedEvent eventArgs) { }
    public void OnEngineError(TranscriptionErrorEvent eventArgs) { }
    public void OnWorkerStatusChanged(WorkerStatusChangedEvent eventArgs) { }
}
```

For smaller integrations, the callback helpers map directly to the same observer surface:

- `SubscribeSessionStarted(...)`
- `SubscribePartials(...)`
- `SubscribeFinals(...)`
- `SubscribeSessionEnded(...)`
- `SubscribePhraseMatches(...)`
- `SubscribeErrors(...)`
- `SubscribeWorkerStatus(...)`

## Registering phrase triggers

```csharp
using BepInEx;
using VoiceTranscription.Api.Services;
using VoiceTranscription.Api.Triggers;
using VoiceTranscription.Api.Triggers.Enums;

[BepInPlugin("example.voice-transcription.routing", "Routing Example", "0.1.0")]
public sealed class RoutingExamplePlugin : BaseUnityPlugin {
    private IDisposable? _route;

    private void Awake() {
        var service = VoiceTranscriptionServices.Current;
        if (service == null) {
            return;
        }

        _route = service.RegisterPhraseTrigger(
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
    }

    private void OnDestroy() => _route?.Dispose();
}
```

## Service contract

`ITranscriptionService` is the main downstream entry point. It exposes:

- `IsAvailable`
- `CurrentConfig`
- `GetActiveSession()`
- `GetRecentSessions()`
- `GetWorkerStatus()`
- `Subscribe(...)`
- `SubscribeSessionStarted(...)`
- `SubscribePartials(...)`
- `SubscribeFinals(...)`
- `SubscribeSessionEnded(...)`
- `SubscribePhraseMatches(...)`
- `SubscribeErrors(...)`
- `SubscribeWorkerStatus(...)`
- `RegisterPhraseTrigger(...)`
- `UnregisterPhraseTrigger(...)`

## Observer contract

`ITranscriptObserver` receives the full event surface:

- `OnSessionStarted(...)`
- `OnPartialResult(...)`
- `OnFinalResult(...)`
- `OnSessionEnded(...)`
- `OnPhraseMatched(...)`
- `OnEngineError(...)`
- `OnWorkerStatusChanged(...)`

## Event types

| Type | Purpose |
| --- | --- |
| `TranscriptSessionStartedEvent` | Session became visible and active. |
| `TranscriptPartialEvent` | Incremental transcript update. |
| `TranscriptFinalEvent` | Final transcript update, with chunk / stream finality flags. |
| `TranscriptSessionEndedEvent` | Session completed or was discarded. |
| `PhraseMatchedEvent` | Phrase trigger match notification. |
| `TranscriptionErrorEvent` | Operational error or dropped-work notification. |
| `WorkerStatusChangedEvent` | Worker lifecycle update. |

## Transcript model types

| Type | Purpose |
| --- | --- |
| `TranscriptSessionSnapshot` | Immutable view of a transcript session. |
| `TranscriptSessionContext` | Session identity and lifecycle metadata. |
| `TranscriptSessionTextState` | Transcript text state plus segment history. |
| `TranscriptTextContext` | Raw / normalized text plus chunk metadata. |
| `TranscriptSegment` | One transcript segment emitted by the engine. |
| `TranscriptionSourceContext` | Adapter-defined source identity used by filters and display code. |
| `TranscriptionConfig` | Immutable runtime configuration snapshot. |

## Worker model types

| Type | Purpose |
| --- | --- |
| `WorkerStatusSnapshot` | Current worker lifecycle, backend, and latency snapshot. |
| `WorkerRequestProfilingSample` | One captured request profiling sample. |
| `WorkerProfilingSnapshot` | Aggregated profiling data for the debug UI. |
| `WorkerProfilingAggregateRow` | One aggregate row grouped by request kind or payload bucket. |
| `WorkerProfilingStageBreakdown` | Median timings for the worker stages. |

## Phrase routing types

| Type | Purpose |
| --- | --- |
| `PhraseTrigger` | Concrete trigger definition for straightforward registrations. |
| `PhraseTriggerDefinition` | Base trigger configuration. |
| `PhraseSourceFilter` | Restricts matches by source kind, source id, or local-vs-remote. |
| `PhraseMatchMode` | `Exact`, `Contains`, `Regex`, or `Fuzzy`. |
| `TranscriptTextKind` | Match against raw or normalized text. |
| `PhraseTriggerHandle` | Stable handle used for unregistering a route. |

## Identifier and enum types

| Type | Purpose |
| --- | --- |
| `TranscriptSessionId` | Opaque session identifier. |
| `LogicalStreamId` | Opaque logical stream identifier. |
| `WorkerLifecycleState` | `Stopped`, `Starting`, `Running`, `Degraded`, `Failed`. |
| `TranscriptionBackend` | `Cpu`, `Vulkan`, or `Auto`. |
| `TranscriptionModelPreset` | Known local model preset. |
| `TranscriptionSource` | Coarse source kind used by transcript events. |
| `TranscriptionSourceKind` | Source kind used by phrase filters. |

## Usage notes

- All public callbacks are invoked from the managed plugin side, not the native worker.
- Observer implementations should dispose their subscriptions when the plugin unloads.
- Phrase triggers can be scoped to partials, finals, and source filters independently.

