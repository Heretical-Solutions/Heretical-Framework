# Heretical Solutions ScreenRecording

Engine-independent screen recording implementation for engine-free .NET: the headless
recorder state machine over a shared pause-aware clock, constant-frame-rate pacing with
strictly monotonic output timestamps, bounded backpressure queues with observable overflow
policies, pooled video-frame and audio-buffer paths over shared array pools, live session
telemetry, and the concrete recording configuration/capabilities model. Nothing here
depends on Unity, on a native runtime, or on a DI container. Capture sources and encoders
plug in behind injected delegates, so the recorder runs headlessly in tests and behind a
composition layer in production.

## Packages

- `HereticalSolutions.ScreenRecording`: the recorder implementation — `ScreenRecorder`,
  `RecordingClock`, `ConstantFrameRatePacing`, `BoundedQueue<T>`, `FramePool`,
  `PooledFrame`, `AudioBufferPool`, `PooledAudioBuffer`, `RecordingStats`,
  `RecordingConfiguration`, `RecordingCapabilities`, and the settings concrete types.
  It depends on ScreenRecording.Interfaces at `0.1.0-alpha.1`. See the
  [ScreenRecording.Interfaces module](../ScreenRecording.Interfaces/README.md).

The package targets `net10.0`; tests target `net10.0`. The package is independent of the
Unity source repository and contains no `.meta` or asmdef files. The source namespaces
carry the family's generation suffix, which is stripped to the bare
`HereticalSolutions.ScreenRecording` namespace per D-015; original identifiers remain
only in `sourcePath`/provenance (see the dossier).

## Recorder lifecycle

`ScreenRecorder` implements `IScreenRecorder` as a single-async-loop state machine.
`StartAsync`/`PauseAsync`/`ResumeAsync`/`StopAsync` are awaited; there is no
fire-and-forget, no async-void, and no sync-over-async. All state is instance-scoped (no
mutable statics), so concurrent recorders are independent and sequential sessions recreate
pipeline state per `Start`. A paused or recording session is torn down deterministically
on `DisposeAsync`.

The encode loop is driven by `RunAsync`, which the composition layer awaits on a background
task. It emits one frame per constant-frame-rate slot anchored to the shared
`RecordingClock`: timestamps are measured from the clock (not derived from a frame
counter), pause suspends the clock so paused wall-time never produces timestamps, and the
slot schedule is clock-anchored so duration equals real unpaused elapsed time without
drift. Output PTS is clamped to be strictly monotonic (muxers reject non-increasing
timestamps).

## Composition seams

The recorder is constructed around an injected frame producer and frame encoder:

```csharp
using System.Threading;
using HereticalSolutions.ScreenRecording;

var recorder = new ScreenRecorder(
    frameRate: 30,
    produceFrame: (ptsTicks, ct) => new ValueTask<IVideoFrame>(captureNextFrame(ptsTicks)),
    encodeFrame: (frame, ct) => encodeOneFrame(frame));

if (recorder.CanRecord(config, out string reason))
{
    await recorder.StartAsync(config, CancellationToken.None);
    // The composition layer awaits RunAsync on a background task;
    // cancellation via StopAsync/disposal ends the loop.
    RecordingResult result = await recorder.StopAsync(CancellationToken.None);
}
```

In production the delegates are built by the composition layer from a platform capture
source and the encoder backend; in tests they are fakes, which keeps the loop
headlessly testable. The concrete encoder backend (FFmpeg) and the platform capture
adapters are separate later migration candidates; this package contains no encoder
implementation and no native payload.

## Pacing, queues, and pooling

- `ConstantFrameRatePacing` emits exactly one output frame per 1/FrameRate slot anchored
  to the absolute clock; a stalled capture yields multiple due slots and the caller
  duplicates the last frame, holding duration without drift.
- `BoundedQueue<T>` is a bounded single-consumer FIFO hand-off between a producer and the
  encode loop; the overflow policy (`DropNewest`/`DropOldest`) plus drop counters make
  quality loss observable instead of silent unbounded growth. Dropped items are disposed
  so their buffers return to the pool.
- `FramePool`/`AudioBufferPool` rent `PooledFrame`/`PooledAudioBuffer` objects backed by
  `ArrayPool<T>.Shared` buffers for a zero-allocation steady-state path; disposing a
  rented item exactly once returns its buffer.

## Scope

This package is the implementation half of the ScreenRecording family
(D-026/D-027): the canonical source core folder is imported as the
`HereticalSolutions.ScreenRecording` package next to the already-landed
`HereticalSolutions.ScreenRecording.Interfaces` contracts. The superseded generation-1
`Screen recording` folder is excluded per D-007. The FFmpeg encoder backend (a native
third-party dependency requiring configuration-specific license/provenance review), the
`.Unity`/`.Capture.Unity`/`.Audio.Unity`/`.Editor`/`.UI` adapters, and the Unity-coupled
source tests are separate later migration candidates. There is no DI binder in the source
core (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ScreenRecording
```

Builds the package on `net10.0`, runs the imported behavior tests, inspects
package/provenance, and compiles an implementation consumer with the exact declared
closure (this package + ScreenRecording.Interfaces).

See the [module dossier](../../docs/migration/modules/screenrecording.md).