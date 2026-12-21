# HereticalSolutions.Audio.Drivers.SDL2

Engine-independent SDL2 audio driver for Heretical Framework: a
`SDL_QueueAudio` push-model backend (no raw audio callbacks in managed code —
voices push PCM chunks and the SDL audio thread drains them), its driver-catalog
registration, the SDL2 listener pose holder, and the SDL2 source template with
its buffer/voice lifecycle. The driver honestly advertises only `Playback` +
`DeviceEnum` capabilities: SDL2 has no built-in 3D, so spatialization is left
to higher-level mixers such as Audio.ControlBoard.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.SDL2` | `SDL2Driver` (device open with a fixed float32 `AudioSpec`, device enumeration, PCM buffer/source/voice creation, 2048-frame gain-scaled queueing, shutdown), `SDL2Buffer` (declared in `SDL2Driver.cs`; PCM holder with computed duration), `SDL2DriverRegistration` (idempotent catalog registration), `SDL2Listener` (pose holder — SDL2 has no built-in listener), `SDL2Source` (source template wrapping an `SDL2Buffer`), and `SDL2Voice` (queue-driven voice with float32/16-bit gain paths). |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` (`IAudioDriver`, `IDeviceEnumerationDriver`,
  `ISource`, `IVoice`, `IBuffer`, `IListener`, and the settings/capability types).
- `HereticalSolutions.Audio.Core` (`DecoderFactory` for `CreateBufferFromFile`,
  `DriverCatalog` for registration).
- `HereticalSolutions.Logging.Interfaces` (`ILogger`, accepted by the optional
  `SDL2Driver` constructor).

Third-party (MIT; exact-pinned via central package management):

- `Silk.NET.SDL` `[2.23.0]` — the SDL2 bindings; the native SDL2 binaries
  (`Ultz.Native.SDL` 2.32.10, Zlib) arrive only as the package's `runtimes`
  assets resolved by consumers. Transitive: `Silk.NET.Core` 2.23.0 (MIT),
  `Silk.NET.Maths` 2.23.0 (MIT), `Microsoft.Extensions.DependencyModel` 9.0.9
  (MIT), `Microsoft.DotNet.PlatformAbstractions` 3.1.6 (MIT). License texts and
  the full transitive inventory are evidenced in the root `THIRD_PARTY_NOTICES.md`
  (DearImGui section — the same dependency set) and `docs/migration/third-party-ledger.md`.

## Example

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.Drivers.SDL2;

SDL2DriverRegistration.Register();

using var driver = new SDL2Driver();
if (driver.Initialize(new AudioSettings { SampleRate = 44100 }))
{
    var format = new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16 };
    var buffer = driver.CreateBuffer(pcmBytes, format, "click");
    var source = driver.CreateSource(buffer, "click");
    using var voice = driver.Play(source);
    // Drive the queue from the game loop:
    driver.Update(deltaTime);
}
```

`Update(deltaTime)` must be called each frame: it pushes the pending PCM chunks
into the SDL device queue. Playback starts immediately on `Play`; `Stop` clears
the device queue (the documented SDL2 caveat: this flushes every voice's queued
audio, not just the stopped voice).

## Migration notes

Source namespace `HereticalSolutions.Audio.Drivers.SDL2` is unchanged from the
pinned source (no generation suffix to strip; D-015 not applicable, token-level
residue check zero). Four of the five files land byte-identical to the pin; `SDL2Voice.cs` carries the
recorded comment-only XML escape (angle brackets in its doc summary, zero behavior
change). The known
SDL2-driver quirks (the no-op `createPcm16` copy, device-global `Stop`, the
structurally unreachable `Paused` state, the stale float32 comment, and the
last-full-frame `Seek` clamp) are carried verbatim and disclosed in the module
dossier — see `docs/migration/modules/audio-drivers-sdl2.md`.