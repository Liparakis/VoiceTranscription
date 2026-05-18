# Backend Profiling Debug Tab Design

## Goal

Add a new profiling tab to the transcription debug panel that exposes detailed backend throughput attribution for each worker request without changing transcription behavior, decode settings, or model quality.

The immediate purpose is to explain the current latency floor:

- partial-sized requests are roughly `410-420 ms`
- larger final requests are roughly `450-500 ms`

This strongly suggests a large fixed or semi-fixed backend cost per request. The profiling work should identify how much time is spent in:

- managed roundtrip overhead
- native worker request handling
- PCM conversion and resample
- `whisper_full`
- text extraction and response write

## Non-Goals

This pass must not:

- optimize performance yet
- change scheduler behavior
- change segmentation policy
- change model choice or decode configuration
- add persistent profiling logs or high-volume runtime spam

This is an attribution pass only.

## Current Context

The managed pipeline already distinguishes partial/final scheduling well enough for natural speech. The next bottleneck is backend throughput.

Relevant constraints:

- requests are serialized through one provider lock
- each request does a full managed-to-native pipe roundtrip
- the native worker currently performs a full `whisper_full(...)` call per request
- Vulkan is already active on the target machine (`RX 6700 XT`)
- the Vulkan build path is fragile because the native worker publish step currently fails on unresolved `ggml-vulkan` symbols `add_rms_data` and `add_rms_len`

That means the profiling UI must help determine whether the next optimization target is:

- worker-side fixed overhead
- `whisper_full` compute cost
- Vulkan/backend inefficiency
- app-to-worker roundtrip overhead

## User-Facing Outcome

Add a new debug panel tab dedicated to backend profiling.

The tab should let the user answer:

- How much time is spent inside the native worker versus total roundtrip?
- How much time is spent in `whisper_full` specifically?
- Does latency scale mainly with payload size or is there a large fixed floor?
- Do partial and final requests differ mostly by payload size or by other overhead?

The panel should be readable during normal testing and should not depend on noisy runtime logs.

## Architecture

### 1. Native worker profiling payload

Extend the worker response format to optionally include an additive profiling payload after the existing status/message fields.

Each request should produce stage timings for:

- request read / payload load
- PCM16 conversion and resample/downmix
- `whisper_full`
- text extraction / segment assembly
- response write preparation
- total native worker request time

Per-request metadata should include:

- request kind (`Partial`, `Final`, `Ping`)
- active backend
- `pcmBytes`
- `sampleRate`
- `channels`
- derived output sample count where available

Design constraint:

- this must be additive and versionable
- profiling data must not be encoded as an ad hoc text blob
- the existing pipe protocol should remain backward-compatible within this codebase by changing both sides together in one coherent versioned update

### 2. Managed provider attribution

The managed provider should capture:

- total provider roundtrip time
- native worker profiling payload
- request kind
- payload size bucket
- backend
- success/failure status

The provider should publish these measurements into an in-memory profiling store rather than logs.

### 3. Aggregation model

Profiling should be aggregated in memory with bounded history.

Recommended retained views:

- recent samples ring buffer
- rolling stats by request kind
- rolling stats by payload bucket
- rolling stage medians/p95

Suggested payload buckets:

- `<= 48 KB`
- `49-96 KB`
- `97-192 KB`
- `> 192 KB`

Suggested metrics:

- count
- median total roundtrip ms
- p95 total roundtrip ms
- median native total ms
- median `whisper_full` ms
- median conversion/resample ms
- median non-`whisper_full` overhead ms

Derived values:

- roundtrip overhead = total roundtrip ms - native total ms
- compute ratio = `whisper_full` ms / native total ms

### 4. Debug panel tab

Add a new tab to `TranscriptionDebugPanel`.

The tab should show:

#### Overview

- current requested/actual backend
- sample count collected
- whether profiling is enabled
- recent aggregate median/p95 totals

#### Request-kind summary

Separate rows for:

- partial
- final

Each row should include:

- count
- median roundtrip ms
- p95 roundtrip ms
- median native total ms
- median `whisper_full` ms
- median managed/native overhead ms

#### Payload-bucket summary

Rows grouped by payload bucket with the same median/p95 metrics.

This is essential for determining whether the latency floor is fixed or payload-driven.

#### Stage breakdown

A stage-oriented view that shows median contribution for:

- request read
- conversion/resample
- `whisper_full`
- text assembly
- response write/prep

This can be either a simple table or proportional text bars if easy to maintain.

#### Recent samples

A small recent-samples table for sanity checks, limited to a short ring buffer.

Columns:

- timestamp or sequence
- request kind
- backend
- payload bytes
- roundtrip ms
- native total ms
- `whisper_full` ms
- conversion ms

### 5. Logging policy

Profiling must not reintroduce the log spam that was just removed.

Rules:

- profiling data goes to in-memory stores and the debug panel
- only exceptional failures should log warnings/errors
- no per-request info logging for profiling

## Data Structures

Managed types should be introduced for:

- worker request profiling sample
- aggregated stats
- payload bucket classification
- recent-sample ring buffer state

Native types should represent:

- stage timings for one request
- backend name / kind
- response profiling block

These types should be explicit and strongly typed. Avoid encoding profiling into free-form strings.

## Protocol Design

The profiling block should be appended to worker responses in a version-aware way.

Recommended shape:

- existing response status byte
- existing response message string
- boolean `hasProfiling`
- profiling version byte
- fixed ordered numeric fields for stage timings and metadata

Reasoning:

- simple to parse
- low overhead
- future additive extension possible by versioning
- no JSON/string parsing overhead in the critical path

## Error Handling

If profiling parsing fails:

- transcription should still fail fast for protocol mismatch during development
- do not silently continue with corrupted attribution data

If profiling is temporarily unavailable:

- debug panel should clearly show no data / unavailable rather than fake zeros

## Testing Strategy

### Native/managed protocol validation

- confirm provider can parse profiling-enabled responses
- confirm ping/partial/final still function correctly
- confirm malformed or mismatched profiling payload fails clearly

### Profiling correctness

- confirm collected samples have non-negative stage timings
- confirm native total is at least as large as major stage totals
- confirm roundtrip time is at least native total
- confirm payload bucketing behaves correctly

### UI validation

- debug tab renders with no samples
- debug tab renders with mixed partial/final samples
- recent samples remain bounded
- aggregate views update over time without unbounded memory growth

## Success Criteria

This work is successful if, after running normal speech tests, the debug panel can answer:

1. How much of small-request latency is fixed overhead versus `whisper_full` time?
2. Whether larger payloads materially increase `whisper_full` time or whether latency stays nearly flat.
3. Whether managed roundtrip overhead is large enough to matter.
4. Whether Vulkan backend time is dominated by compute or by non-compute request overhead.

If the tab cannot answer those questions clearly, then the profiling pass failed even if the UI looks complete.

## Likely Follow-up Work

This design intentionally sets up the next optimization phase but does not perform it.

Expected next candidates after attribution:

- optimize PCM conversion/resample path
- reduce copy/pipe overhead
- investigate Vulkan backend behavior inside `whisper_full`
- consider state reuse / streaming decode if fixed cost remains dominant

## Self-Review

Checked for:

- placeholder text: none
- internal contradictions: none identified
- scope creep: avoided optimization work in this pass
- ambiguity: payload buckets, stage list, and tab contents are explicit enough to implement
