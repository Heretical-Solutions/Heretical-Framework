# HereticalSolutions.Audio.Drivers.SteamAudio

The Steam Audio driver for Heretical Framework: the `SteamAudioDriver` backed by Valve's
Steam Audio (phonon) through the `SteamAudio.NET` bindings, rendering every playing voice
through phonon distance attenuation and binaural HRTF (built-in SADIE II) into a private
SDL2 output sink. The driver advertises a truthful capability set: playback, spatial audio,
and HRTF; no occlusion (the source's Simulator geometry integration is documented future
work). Driver-owned buffers decode 8/16/32-bit PCM, downmix to mono, and linearly resample
to 44.1 kHz before phonon upload; voices carry their own phonon direct/binaural effect
lifecycle; the global listener wrapper tracks position/forward/up/velocity. Where the phonon
native or an audio device is absent, `Initialize` fails cleanly (returns `false`) and every
driver surface stays safe.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.SteamAudio` | `SteamAudioDriver` (with `ISpatialAudioDriver` + `IHRTFDriver`), `SteamAudioDriverRegistration`, `SteamAudioBuffer` (raw PCM and file-decoded via `Audio.Core`'s `DecoderFactory`), `SteamAudioSource`, `SteamAudioVoice`, `SteamAudioListener`, and the internal `SteamAudioNativeResolver` native-loading support. |

The package targets `net10.0` and is MIT-licensed. It conveys **no native binary itself**:
`eng/inspect-package.py` forbids `runtimes/` and native payloads in module packages (see
Native libraries below); the phonon natives arrive through the declared
`SteamAudio.NET.Natives` dependency's `runtimes/` assets.

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`/`ISpatialAudioDriver`/`IHRTFDriver`, buffer/source/voice/listener contracts, settings, enums, and capability types.
- `HereticalSolutions.Audio.Core` — `DriverCatalog` (registration), `AudioException`/`AudioErrorCode`, and `DecoderFactory` (file format/duration probing behind `SteamAudioBuffer.CreateBufferFromFile`).
- `HereticalSolutions.Logging.Interfaces` — the optional `ILogger` accepted by the `SteamAudioDriver(ILogger)` constructor.

Third-party (exact-pinned via central package management):

- `SteamAudio.NET` `[4.6.1]` — the maintained C# P/Invoke bindings for Valve's Steam Audio
  (Phonon) (`SteamAudio.IPL.*`), MIT ("Copyright (c) 2025 Mirsario & Contributors"). Zero
  transitive dependencies.
- `SteamAudio.NET.Natives` `[4.6.1]` — Valve's Steam Audio (phonon) native binaries packaged
  as NuGet `runtimes/` assets for linux-x64/x86, win-x64/x86, osx-universal, and android
  RIDs. Conveys Valve's Apache-2.0 Steam Audio license plus the bundled-component closure
  (Intel IPP/Embree, FFTS, PFFFT, MySOFA, AMD RadeonRays/TrueAudio Next, CIPIC HRTF, Google
  Spherical Harmonics — all permissive; see `licenses/`).
- `Silk.NET.SDL` `[2.23.0]` — the SDL2 bindings the driver's private output sink P/Invokes
  through (same exact pin as the landed DearImGui/SDL2/InputManagement.Silk consumers; its
  `Ultz.Native.SDL` closure conveys the SDL2 natives). MIT.

## Native libraries

The driver P/Invokes phonon (`DllImport("phonon.dll")`, hard-coded by the bindings on every
platform) and SDL2 (through `Silk.NET.SDL`).

- **phonon:** supplied by the `SteamAudio.NET.Natives` package's `runtimes/<rid>/native/`
  assets. The bindings' hard-coded Windows file name does not resolve on Unix under default
  loader probing (verified empirically during the migration), so the module ships an internal
  `SteamAudioNativeResolver` that maps `phonon.dll` to the extension-less `phonon` name on
  non-Windows platforms — resolving `libphonon.so`/`libphonon.dylib` from the package's
  runtimes assets. Where no native ships for the RID, the load fails with
  `DllNotFoundException`, which `Initialize` catches and reports as clean driver-inactive
  degradation.
- **SDL2:** supplied by `Silk.NET.SDL`'s `Ultz.Native.SDL` 2.32.10 runtimes assets, exactly
  as for the landed DearImGui and SDL2 driver modules.
- **Audio device:** `Initialize` additionally requires an audio device for the driver's
  private SDL2 sink; headless hosts (CI) get a clean `false` with logged diagnostics.

## Usage

Register the driver once at startup, then initialize it like any `IAudioDriver`:

```csharp
using HereticalSolutions.Audio.Drivers.SteamAudio;

SteamAudioDriverRegistration.Register();
// ... or discover it through HereticalSolutions.Audio.Core.DriverCatalog.DiscoverDrivers()

var driver = new SteamAudioDriver(logger); // logger optional
if (driver.Initialize(new AudioSettings { SampleRate = 44100, BufferSize = 1024 }))
{
    var buffer = driver.CreateBuffer(pcmBytes, format);
    var source = driver.CreateSource(buffer);
    var voice = driver.PlayAt(source, position);
    driver.Update(deltaTime); // pump the sink; reaps finished voices
}
```

## Behavior notes

- `Info` declares `SupportedPlatforms` = Windows, Linux (the source declaration; macOS/Android
  natives also ship in the package but are not claimed here).
- The driver's scratch-buffer set (mono input, direct output, binaural output, stereo mix) is
  allocated once at initialization; every voice renders through phonon per frame and the mix
  is queued to the SDL2 sink with ~0.25 s of lead time.
- `GlobalVolume` clamps to [0, 1]; voice volume clamps to [0, 1] and pitch to >= 0.01.
- No streaming buffers: `CreateStreamingBuffer` decodes the file through `DecoderFactory`
  like `CreateBufferFromFile` (source behavior, preserved).
- No occlusion, no environmental/ambisonics capability: those interfaces are not implemented
  (truthful `Capabilities` and `GetCapability<T>`).