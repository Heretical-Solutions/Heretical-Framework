# HereticalSolutions.SpatialAudio.MiniAudio

Non-Unity miniaudio spatial audio backend for Heretical Framework: the engine-independent
spatial backend counterpart of the Unity spatial audio adapter (`SpatialAudio.Unity`). It
composes the existing `Audio.Drivers.MiniAudio` native binding (P/Invoke over the tracked
`lib/miniaudio` binary — the same integration approach, not a reinvented one) and layers the
`ISpatialAudioDriver` spatialization surface the base driver does not implement.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.SpatialAudio.MiniAudio` | `SpatialAudioMiniAudioDriver` (the spatial backend: `IAudioDriver` + `ISpatialAudioDriver` over the composed base driver — 3D source position/velocity/attenuation/min-max-distance/doppler, engine-listener pose routing, speed of sound), `SpatialAudioMiniAudioRegistration` (idempotent `DriverCatalog` registration), and `MiniAudioSpatialNative` (the additional miniaudio spatial P/Invoke bindings: attenuation model, rolloff, min/max distance, direction, cone, pan, spatialization enable, doppler factor). |

The package targets `net10.0` and is MIT-licensed.

## Design

The backend is a **spatial-capable peer driver**, not a fork of the base driver:

- `SpatialAudioMiniAudioDriver` composes a `MiniAudioDriver` (engine, buffers, sources,
  voices, listener) and delegates all playback routing to it.
- `ISpatialAudioDriver` methods route through the base driver's public surface where it
  exists (`MiniAudioVoice.Position`/`Velocity`, `MiniAudioListener.Apply()`) and through the
  module's own spatial P/Invoke bindings where the base driver stops short
  (`ma_sound_set_attenuation_model`, `ma_sound_set_rolloff`, `ma_sound_set_min_distance`,
  `ma_sound_set_max_distance`, `ma_sound_set_doppler_factor`).
- `SpatialAudioMiniAudioRegistration.Register()` adds the driver to the Framework
  `DriverCatalog` so `AudioEngine`/`SpatialAudioEngine` discover it. Call before constructing
  either engine.

Spatialization is miniaudio's OpenAL-equivalent model: distance attenuation
(none/inverse/linear/exponential), stereo panning from listener/source geometry, cones, and
the Doppler effect. HRTF and environmental occlusion are not supported by the consumed native
library (miniaudio 0.11.25) and are not advertised in `Capabilities`.

The driver reports **not-initialized** (never a fake success) when the native miniaudio
library is not loadable, matching the base driver's probe behavior.

## Dependencies

First-party only — no third-party packages, no native code in the package payload, no Unity:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`, `ISource`, `IVoice`, `IListener`,
  `IBuffer`, `ISpatialAudioDriver`, `SpatialSettings`, `DistanceModel`, `AudioDriverInfo`,
  `AudioSettings`, `AudioDeviceInfo`, `BufferFormat`, `VoicePlaybackSettings`.
- `HereticalSolutions.Audio.Core` — `DriverCatalog` (registration), `AudioEngine` (the
  façade's engine).
- `HereticalSolutions.SpatialAudio` — the `SpatialAudioEngine`/`SpatialAudioSource`/
  `SpatialAudioListener` façade this backend feeds.
- `HereticalSolutions.Audio.Drivers.MiniAudio` — the composed base driver + native binding.
- `HereticalSolutions.Logging.Interfaces` — optional `ILogger`.

The native miniaudio library (`libminiaudio.so` / `miniaudio.dll` / `libminiaudio.dylib`,
0.11.25) is a tracked binary under `lib/miniaudio/` per the workspace §6.4 rules and is
**not** carried in the NuGet package payload; consumers deploy the platform-appropriate
native where the host loads it. Full provenance: `lib/miniaudio/0.11.25/manifest.json`.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio;
using HereticalSolutions.SpatialAudio.MiniAudio;

// Register the backend before constructing the engines.
SpatialAudioMiniAudioRegistration.Register();

using var audioEngine = new AudioEngine(new AudioSettings
{
	PreferredDriverName = "MiniAudio Spatial"
});
using var spatial = new SpatialAudioEngine(audioEngine);

var listener = spatial.CreateListener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, "main");
IBuffer buffer = spatial.LoadBuffer("sounds/footstep.wav", "footstep");

var source = spatial.CreateSource(buffer, "footsteps");
source.Position = new Vector3(2f, 0f, 5f);

IVoice voice = source.Play();   // 3D at source.Position (the driver is spatial-capable)
spatial.Update(1f / 60f);       // listener pose + source position sync, stopped-voice reclamation
```

## Scope

This module is **authored** (not a source migration): it is the non-Unity spatial audio
backend the Unity `SpatialAudio.Unity` adapter's engine-independent counterpart. It consumes
the merged `Audio.Interfaces`, `Audio.Core`, `SpatialAudio`, and `Audio.Drivers.MiniAudio`
packages as-is and adds the spatialization surface they anticipate but do not implement over
miniaudio. No Unity dependencies. No new native dependency (reuses the tracked miniaudio
0.11.25 binary already recorded under `lib/miniaudio/`).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/SpatialAudio.MiniAudio
```

Builds the package on `net10.0`, runs the authored tests (registration, guard paths, spatial
routing against the base driver, attenuation/panning math), inspects package/provenance, and
verifies the release manifest and import hashes.

## License

MIT — see the repository root `LICENSE`. The miniaudio native dependency is dual
Unlicense/MIT-0 (the product complies under the public-domain option); exact text at
`licenses/miniaudio-0.11.25-LICENSE.txt`.