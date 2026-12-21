# HereticalSolutions.SpatialAudio

Engine-independent spatial audio façade for Heretical Framework: a peer consumer of
`Audio.Core` and the audio drivers (like Music Player) that wraps an existing `AudioEngine`
with spatial sources and listeners, driver-backed ref-counted buffer caching, published voice
lifecycle events, and per-frame synchronization of source positions and listener pose into the
driver's `ISpatialAudioDriver` capability.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.SpatialAudio` | `SpatialAudioEngine` (façade: listener/source registries, primary-listener selection, buffer cache passthrough, 2D/3D convenience playback, per-frame `Update`, ordered `Dispose`), `SpatialAudioSource` (transform-driven source template wrapper owning its live voices, position/velocity sync, and stopped-voice reclamation), `SpatialAudioListener` (pose wrapper pushing into the driver listener), `SpatialAudioMath` (consumer-side distance-attenuation and Doppler helpers over `AudioMath`), and the `VoiceStartedEvent`/`VoiceStoppedEvent` structs published through the engine's `AudioEventHub`. |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party only — no third-party packages, no native code, no Unity payload:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`, `ISource`, `IVoice`, `IListener`,
  `IBuffer`, `ISpatialAudioDriver` (spatialization capability), `SpatialSettings`,
  `VoicePlaybackSettings`, `BufferFormat`, `PlaybackMode`, `DistanceModel`.
- `HereticalSolutions.Audio.Core` — `AudioEngine` (driver selection, voice pool, buffer cache),
  `BufferCache`, `AudioEventHub`, `AudioMath`.
- `HereticalSolutions.Logging.Interfaces` — `ILogger`, accepted by the `SpatialAudioEngine`
  constructor (optional).

There is no DI binder: the source family declares none, so the module is binder-less (D-017).
Drivers sit above this package (Lego layering) and must be registered through
`DriverCatalog.RegisterDriverType` before the `AudioEngine` is constructed; the façade itself
registers nothing.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.SpatialAudio;

// The AudioEngine must be constructed over a registered, initialized driver.
using var audioEngine = new AudioEngine(new AudioSettings());
using var spatial = new SpatialAudioEngine(audioEngine);

var listener = spatial.CreateListener(Vector3.Zero, Vector3.UnitZ, Vector3.UnitY, "main");
IBuffer buffer = spatial.LoadBuffer("sounds/footstep.wav", "footstep");

var source = spatial.CreateSource(buffer, "footsteps");
source.Position = new Vector3(2f, 0f, 5f);

IVoice voice = source.Play();   // 3D at source.Position when the driver is spatial-capable
spatial.Update(1f / 60f);       // listener pose + source position sync, stopped-voice reclamation

spatial.Play2D(buffer, volume: 0.5f);            // non-spatial convenience path
spatial.Play3D(buffer, new Vector3(1f, 0f, 0f)); // one-shot 3D convenience path
spatial.ReleaseBuffer("footstep");               // ref-counted release (disposed at zero)
```

## Scope

The imported source keeps its `HereticalSolutions.SpatialAudio` namespace and public surface
byte-identical to the pin. The legacy spaced `Spatial audio*` family folders (documentation-only
core, `.Interfaces`, `.Primitives`, `.Tests`, `.Unity`) are superseded V1 code — every public
type carries the source's own `[Obsolete("Superseded by the new Audio framework ...")]` marker —
and are excluded per D-007; their contracts already live in the landed `Audio.Interfaces`
(`ISpatialAudioDriver` and friends). The `.Unity` adapter is out of scope for this migration.
See the [module dossier](../../docs/migration/modules/spatialaudio.md) for the canonicality
audit, exclusions, and verification evidence.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/SpatialAudio
```

Builds the package on `net10.0`, runs the authored tests, inspects package/provenance, and
verifies the release manifest and import hashes. Consumer-case execution is deferred (the
closure carries third-party transitive dependencies through `Audio.Core`); see the dossier.

## License

MIT — see the repository root `LICENSE`.