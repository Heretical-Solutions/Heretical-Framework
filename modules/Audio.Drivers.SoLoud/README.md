# HereticalSolutions.Audio.Drivers.SoLoud

The SoLoud audio driver for Heretical Framework: the `Sharploud`-backed `SoLoudDriver` with
full 3D positional playback (`play3d` / `set3dSourceParameters`, Doppler factor, min/max
distance, attenuation models), driver-owned buffers and streaming buffers whose format and
duration are probed through `Audio.Core`'s `DecoderFactory`, source templates, voices with
native-state synchronization, the global-listener wrapper, and explicit native-handle teardown
that suppresses the binding finalizers which would otherwise crash the process when the native
library is unavailable. The driver advertises a truthful capability set: spatial audio and
streaming, no HRTF, no occlusion. Where the native library is absent, `Initialize` fails
cleanly (returns `false`) and every driver surface stays safe.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.SoLoud` | `SoLoudDriver` (with `ISpatialAudioDriver`), `SoLoudDriverRegistration`, `SoLoudBuffer` (raw PCM, file, and streaming), `SoLoudSource`, `SoLoudVoice`, `SoLoudListener`, and the internal `SoLoudNativeBindings` teardown P/Invoke. |

The package targets `net10.0` and is MIT-licensed. It conveys **no native binary**: `eng/inspect-package.py` forbids `runtimes/` and native payloads in module packages (see Native libraries below).

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`/`ISpatialAudioDriver`, buffer/source/voice/listener contracts, settings, enums, and capability types.
- `HereticalSolutions.Audio.Core` — `DriverCatalog` (registration), `AudioException`/`AudioErrorCode`, and `DecoderFactory` (file format/duration probing behind `SoLoudBuffer`).
- `HereticalSolutions.Logging.Interfaces` — the optional `ILogger` accepted by the `SoLoudDriver(ILogger)` constructor.

Third-party (exact-pinned via central package management):

- `Sharploud` `[2020.2.7]` — the managed SoLoud bindings (`SoLoud.Soloud`, `SoLoud.Wav`, `SoLoud.WavStream`, `SoLoud.SoloudObject`) used by every driver surface. MIT (package-declared and upstream repository). The package also carries the Windows x64 native `soloud_x64.dll` as a `lib/` asset, so Windows consumers receive the native through the dependency graph.

## Native libraries

SoLoud is a native audio engine; the managed bindings P/Invoke into it (`DllImport("soloud_x64")`).

- **Windows x64:** supplied by the `Sharploud` package (`lib/netstandard2.1/soloud_x64.dll`). The native is SoLoud-derived and keeps its zlib/libpng license; the binding package itself is MIT.
- **Linux x64:** the tracked Heretical fork build at `lib/soloud/2020.02/runtimes/linux-x64/native/libsoloud_x64.so` (repository root), with full provenance in `lib/soloud/2020.02/manifest.json`: a build of SoLoud (upstream `jarikomppa/soloud`, zlib/libpng) at fork mirror commit `e82fd32c1f62183922f08c14c814a02b58db1873`, full C API, miniaudio backend, stb_vorbis in, openmpt stubbed, GCC 13.3.0. The file is byte-identical (sha256 `279703a6238d1145723a8f16b44fc28c0926eb9352c5f10ea44366a9ece8a309`) to the source project's `Assets/Scripts/Framework/Spatial audio.Unity/Plugins/soloud_x64.so` at the migration pin, renamed to the .NET loader convention (`libsoloud_x64.so`) for `DllImport("soloud_x64")` resolution.
- **macOS / Android / iOS:** no native ships here; per the source project's plan documents those platforms build the fork on demand. The driver degrades cleanly where a native is absent.

Linux x64 consumers must deploy `libsoloud_x64.so` next to the application or on the loader
search path (for example `LD_LIBRARY_PATH`). The genuine `Sharploud` 2020.2.7 NuGet package
contains no Linux native — verified against the nuget.org package during migration — so the
tracked `lib/` copy is the only Linux distribution channel in this repository.

## Usage

```csharp
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.Drivers.SoLoud;

SoLoudDriverRegistration.Register();

var driver = new SoLoudDriver();
if (driver.Initialize(new AudioSettings { SampleRate = 44100 }))
{
    // Create buffers, sources, voices, and the listener as usual.
    driver.Update(deltaTime);
    driver.Dispose();
}
// Initialize returns false when the native library cannot be loaded.
```

## Tests

`modules/Audio.Drivers.SoLoud/tests/HereticalSolutions.Audio.Drivers.SoLoud.Tests` covers
registration/catalog identity and idempotence, the truthful capability set, and the full
uninitialized/P/Invoke guard surface (buffer-creation rejection, play argument guards, counts
and no-op safety, local-only volume/speed-of-sound setters, listener creation, foreign-buffer
source rejection, and the clean native-absent `Initialize` failure). The source project's
`SoLoudDriverTests` integration fixture is excluded because it depends on unmigrated
SteamAudio/Resonance drivers and a real audio device.

Build, test, and package with `python3 eng/verify-module.py modules/Audio.Drivers.SoLoud`
from the repository root.