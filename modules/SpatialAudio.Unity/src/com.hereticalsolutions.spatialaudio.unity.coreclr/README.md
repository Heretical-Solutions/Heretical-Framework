# com.hereticalsolutions.spatialaudio.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework spatial audio stack — the
core (ImGui-free) adapter of the spatial audio Unity family.

This is a **fresh design over the landed engine-independent
`HereticalSolutions.SpatialAudio` core**, not a port of the legacy `Spatial audio.Unity`
source folder (that folder and its `SpatialAudio.Primitives`/`SpatialAudio.Interfaces`
satellites are excluded; zero legacy bytes are imported — see `migration.json` and
`docs/migration/modules/spatialaudio-unity-design.md`).

- Runtime assembly: `Heretical.SpatialAudio.Unity.CoreCLR`; namespace
  `HereticalSolutions.SpatialAudio.Unity`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Components

- `SpatialAudioUnityBootstrap` — scene-level owner of the façade. Serialized audio
  settings build an `AudioEngine`, which is injected into a `SpatialAudioEngine`; the
  bootstrap ticks the façade each frame and disposes it on destroy. An
  `Initialize(AudioEngine)` overload accepts a preconstructed engine for full consumer
  control. **Drivers are never constructed or owned here** — register driver types from
  project code before initialization (the catalog ships empty by design).
- `SpatialAudioListenerUnity` — binds a Transform to a spatial listener; creates the
  listener on enable, syncs pose properties each frame (the engine tick pushes the
  primary listener pose into the driver), destroys it on disable. Optional Rigidbody
  velocity.
- `SpatialAudioSourceUnity` — binds a Transform to a spatial source; resolves the buffer
  from an `AudioClip` (PCM-converted) or a file path, creates the source on enable,
  syncs position/velocity each frame, stops and destroys the source on disable.
  Optional Rigidbody velocity (with a transform-delta fallback) and buffer-release
  ownership flag.
- `SpatialAudioVector3Extensions` — `UnityEngine.Vector3` ↔ `System.Numerics.Vector3`
  conversions.
- `AudioClipPcmConverter` — `AudioClip` → little-endian interleaved PCM bytes +
  `BufferFormat` (16-bit default; 24/32 supported).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs and
**no** natives. The consuming project provides the framework packages at the project
level first, then installs this adapter, and the assembly's `precompiledReferences`
resolve against the project-provided DLLs through the generated `ReferencePath` bridge.
See `docs/migration/upm-distribution.md` §9.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.SpatialAudio` `0.1.0-alpha.1` (`net10.0`) — the `SpatialAudioEngine`
  façade, `SpatialAudioListener`, `SpatialAudioSource`, `SpatialAudioMath`.
- `HereticalSolutions.Audio.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `IAudioDriver`,
  `ISource`, `IListener`, `IBuffer`, `BufferFormat`, `SpatialSettings`, `DistanceModel`,
  `PlaybackMode`, `AudioSettings`.
- `HereticalSolutions.Audio.Core` `0.1.0-alpha.1` (`net10.0`) — `AudioEngine`,
  the driver catalog/selector.
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `ILogger` (the
  bootstrap's optional logger passthrough); carried by the closure above.
- One or more drivers, e.g. `HereticalSolutions.Audio.Drivers.Null` (native-free, for
  headless/edit-mode smoke tests), `.SoLoud`, `.OpenALSoft`, `.SDL2`, `.MiniAudio`,
  `.SteamAudio` — all `0.1.0-alpha.1`. The chosen driver's natives are governed by that
  driver package, not this adapter.

Runtime `precompiledReferences`: `HereticalSolutions.SpatialAudio.dll`,
`HereticalSolutions.Audio.Interfaces.dll`, `HereticalSolutions.Audio.Core.dll`, and
`HereticalSolutions.Logging.Interfaces.dll`. After the project-level restore, run the
consuming project's `eng/unity-nuget-reference-path.py` generator so the bridge emits the
matching `ReferencePath` entries.

## Driver registration (consumer code)

Register the desired driver type(s) before the bootstrap initializes — for example from a
startup hook in project code:

```csharp
using HereticalSolutions.Audio.Drivers.Null;
using UnityEngine;

public static class SpatialAudioStartup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterDrivers() => NullDriverRegistration.Register();
}
```

The bootstrap's auto-init guard warns when no driver types are registered, making the
ordering requirement discoverable. An empty `preferredDriverName` auto-selects the best
initialized driver by capability score; a non-empty name pins that driver.

## Scene usage

1. Add a `SpatialAudioUnityBootstrap` to a GameObject (configure the serialized audio
   settings; leave auto-init on).
2. Add a `SpatialAudioListenerUnity`, assign the bootstrap reference, enable
   `makePrimary`.
3. Add a `SpatialAudioSourceUnity`, assign the bootstrap reference, an `AudioClip` or a
   buffer file path, and the spatialization/playback fields; enable `playOnAwake` to play
   on enable.

The bootstrap is the only per-frame tick; the listener and source components push
properties and the engine tick pushes them into the driver. Do not call the listener's
`SetPose`/`Apply` or the driver directly per frame from these components.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. Unity-side
verification (editor compile, Null-driver smoke test, real-device test) is a pending
owner action.

## License

MIT. See `LICENSE.md`.