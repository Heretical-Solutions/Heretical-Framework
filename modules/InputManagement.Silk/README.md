# HereticalSolutions.InputManagement.Silk

Engine-independent Silk.NET SDL input backend for the Heretical Framework: SDL2 gamepad
detection with hot-plug and dynamic source enumeration (face/shoulder/dpad/stick-click buttons,
paddles, triggers, sticks, touchpad, gyro, accelerometer, plus unmapped joystick buttons
surfaced as `Paddle1..4`/`ExtraButtonN`), haptic/LED output devices, optional keyboard/mouse
capture under the device-class filter, and timestamped event drain through the thread-safe
input queue.

## Package

- Package ID: `HereticalSolutions.InputManagement.Silk`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.InputManagement`,
  `HereticalSolutions.InputManagement.Interfaces`, `HereticalSolutions.Logging.Interfaces`
  (first-party); `Silk.NET.SDL` `[2.23.0]` (third-party, MIT — exact-pinned via the root
  `Directory.Packages.props`; transitively conveys `Silk.NET.Core` 2.23.0, `Silk.NET.Maths`
  2.23.0, and the native `Ultz.Native.SDL` 2.32.10 SDL2 binaries as `runtimes` assets — the
  same measured closure as DearImGui and Audio.Drivers.SDL2)
- License: MIT (first-party code); the third-party Silk.NET package and the SDL2 native remain
  under their own licenses, recorded in the product notices

Contains the source `Input managementV2.Silk` folder (2 `.cs` files at the pinned revision):
`SilkSDLInputBackend` (SDL init with the V1-lineage HIDAPI/hint configuration, gamepad detect +
hot-plug, keyboard/mouse devices gated by the class filter, timestamped event drain, pending
device-change deferral) and `SDLGamepadDevice` (gamepad device + `IHapticDevice` rumble with
joystick-level fallback + `ILEDDevice` lightbar output via pattern matching). It does not
contain the Unity backend, the samples, the debug UI, the V1 `Input management` family (excluded
per D-007), `.meta` sidecars, or the source process document (`PROGRESS.md`).

The source types `SilkSDLInputBackendV2`/`SDLGamepadDeviceV2` carried generation suffixes; per
D-015 the landed types are `SilkSDLInputBackend`/`SDLGamepadDevice`. Shipped `///`
documentation and the runtime log messages carry no migration/generation vocabulary (D-049).

## Example

```csharp
using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.Silk;

// Gamepad|Sensor by default (the Unity-host split); use EDeviceClass.All for a
// Unity-less host so keyboard and mouse are captured too.
var backend = new SilkSDLInputBackend(logger: null);

if (backend.Initialize())
{
    var manager = new InputManager();
    manager.RegisterBackend(backend);

    // Each frame (main thread):
    manager.Update(1f / 60f); // Update polls + drains the backend
}
```

`SupportsThreadedPolling` is `true`: the backend's event queue is thread-safe, so
`PollEvents` may run on a dedicated input thread (`InputManager.SetInputThreading`) while
`DrainEvents` runs on the main thread.

## Limitations

- Real gamepad behavior — rumble/LED on attached pads, hot-plug of real devices, sensor
  polling — requires hardware and is deliberately not asserted by the tests; the authored suite
  pins the constructor defaults, the pre-initialization no-op contract, the zero-controller
  output guards, and the full headless SDL lifecycle (initialize → poll → drain → shutdown)
  under the dummy video driver with no controller attached. The source family verified the
  hardware paths on DS4, Xbox, and GameSir G7 SE controllers in the Unity project (recorded in
  the module dossier).
- The native `libSDL2` arrives only as the declared packages' `runtimes` assets resolved by
  consumers; no native binary is hand-copied or tracked in this repository.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/InputManagement.Silk
```

Builds the package on `net10.0`, runs the authored guard/contract/lifecycle tests (12 tests),
inspects package/provenance, and verifies the import hashes against the pinned source revision.
The clean-consumer case is deferred like DearImGui's and Audio.Drivers.SDL2's: the exact
closure includes the third-party `Silk.NET.SDL` packages, which the local package feed does not
supply, so consumer verification runs through the publication pipeline (see the dossier).

See the [module dossier](../../docs/migration/modules/inputmanagement.md).