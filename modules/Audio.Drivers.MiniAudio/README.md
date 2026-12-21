# HereticalSolutions.Audio.Drivers.MiniAudio

MiniAudio playback driver for Heretical Framework: a from-scratch P/Invoke binding over the
miniaudio C library. The driver registers itself with the audio driver catalog, probes the
native library at `Initialize` (and reports not-initialized — never a fake success — when the
native library is not loadable), routes playback and spatial voices through native `ma_sound`
objects, and pushes listener poses into the engine-wide miniaudio listener at index 0.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.MiniAudio` | `MiniAudioDriver` + `MiniAudioDriverRegistration`, `MiniAudioNative` P/Invoke bindings, `MiniAudioEngineHandle`, `MiniAudioVoice`, `MiniAudioSource`, `MiniAudioBuffer`/`MiniAudioSourceBuffer`, `MiniAudioListener`. |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party (all coordinated `0.1.0-alpha.1`):

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`, `IVoice`, `ISource`, `IBuffer`,
  `IListener`, and the settings/capability contracts.
- `HereticalSolutions.Audio.Core` — `DriverCatalog` (self-registration) and the
  `AudioException`/`AudioErrorCode` error surface.
- `HereticalSolutions.Logging.Interfaces` — `ILogger`, accepted by the driver constructor.

Native (tracked binary, **not** carried in the package):

- miniaudio 0.11.25 (`libminiaudio.so`, linux-x64) lives under
  [`lib/miniaudio/0.11.25/`](../../lib/miniaudio/0.11.25/) with a full provenance manifest
  (upstream commit `9634bedb5b5a2ca38c1ee7108a9358a4e233f14d`, "Version 0.11.25", Unlicense OR
  MIT-0 dual license, complied under the public-domain option). Deploy the platform-appropriate
  native library where the host loads it (`DllImport("miniaudio")`); the driver probe-fails
  cleanly when it is absent. The Framework package payload deliberately contains no native
  binaries (repository package-content policy).

## Example

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.Drivers.MiniAudio;

MiniAudioDriverRegistration.Register();

var settings = new AudioSettings { PreferredDriverName = "MiniAudio" };
using var engine = new AudioEngine(settings);

var driver = engine.ActiveDriver; // the registered MiniAudio driver
var buffer = driver.CreateBufferFromFile("voice.wav");
var source = driver.CreateSource(buffer);
using var voice = source.PlayAt(new System.Numerics.Vector3(0f, 0f, 5f));
```

## Scope

The imported source keeps its `HereticalSolutions.Audio.Drivers.MiniAudio` namespace
(already version-suffix-free; no D-015 strip was needed). One D-049 documentation hunk was
applied to `MiniAudioDriver.cs` (source-history clause removed from the class summary); all
other files land byte-identical to the pin. The source `Audio.Tests` SDL2/MiniAudio fixture is
excluded (SDL2 unmigrated); the authored suite pins registration, native-absent guards, and
the buffer/source/listener contracts. Real audio playback is not covered by the automated
suite (requires native deployment plus an audio device).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Audio.Drivers.MiniAudio
```

Builds the package and test project under locked restore, runs the authored tests, inspects the
package, and verifies provenance. Consumer-closure verification is deferred for this module
because its transitive closure includes third-party packages (via `HereticalSolutions.Audio.Core`)
that the local-feed consumer harness cannot resolve; the ad-hoc closure spec is recorded in the
module dossier.

See the [module dossier](../../docs/migration/modules/audio-drivers-miniaudio.md) and
[verification evidence](../../docs/migration/modules/audio-drivers-miniaudio-verification.md).