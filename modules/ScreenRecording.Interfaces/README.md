# HereticalSolutions.ScreenRecording.Interfaces

Engine-independent contracts for Heretical Framework screen recording.

## Package

- Package ID: `HereticalSolutions.ScreenRecording.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL-only)
- License: MIT

Contains the screen-recording contract surface: the headless recorder lifecycle
contract (`IScreenRecorder` — asynchronous start/pause/resume/stop over a shared
clock, with `IRecordingStats` telemetry), the push-producer capture contracts
(`ICaptureSource`, `IAudioSource`, `IMainThreadPumped`), the pooled timestamped
frame and buffer contracts (`IVideoFrame`, `IAudioBuffer`, `TimeBase`), the
encoding contracts (`IVideoEncoder`, `IMuxingEncoder`, `EncoderConfig`,
`AudioEncoderConfig`), the session configuration contracts
(`IRecordingConfiguration`, `IVideoSettings`, `IAudioSettings`,
`IEncoderSettings`, `IRecordingCapabilities`), the recorder event args, and the
value objects (`Resolution`, `CaptureRegion`, `Display`, `AudioDevice`,
`RecordingResult`). It does not contain the recorder implementation, the FFmpeg
encoder backend, any Unity adapter, `.meta` files, or asmdefs.

## Example

```csharp
using System.Threading;
using HereticalSolutions.ScreenRecording;

// `recorder` comes from the screen-recording implementation package.
if (recorder.CanRecord(config, out string reason))
{
    await recorder.StartAsync(config, CancellationToken.None);
    recorder.StateChanged += (_, args) => Console.WriteLine($"{args.OldState} -> {args.NewState}");
    recorder.ErrorOccurred += (_, args) => Console.WriteLine(args.IsFatal ? "fatal" : args.ErrorMessage);

    RecordingResult result = await recorder.StopAsync(CancellationToken.None);
    recorder.RecordingCompleted += (_, args) => Console.WriteLine(args.Result.FileSizeBytes);
}
```

## Scope

This package is the contracts boundary of the ScreenRecording family
(D-026/D-027, D-101): the canonical source contracts folder is imported as its
own top-level module. The source namespace carries the family's generation
suffix, which is stripped to the bare `HereticalSolutions.ScreenRecording`
namespace per D-015; original identifiers remain only in `sourcePath`/provenance
(see the dossier).
The superseded generation-1 `ScreenRecording.Interfaces` and `Screen recording`
folders are excluded per D-007. The recorder core, the FFmpeg encoder backend
(a third-party native dependency requiring separate license/provenance review),
the Unity adapters, and the source tests are separate later migration candidates.
There is no DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ScreenRecording.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects
package/provenance, and compiles an interface-only consumer with the exact
declared closure (this package alone).

See the [module dossier](../../docs/migration/modules/screenrecording-interfaces.md).