# HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen

The Resonance Audio (frozen) driver for Heretical Framework: the `ResonanceAudioDriver`
backed by a fork-built Resonance Audio native (Google's archived binaural DSP SDK, frozen at
its final upstream commit) through the driver's own thin C-wrapper P/Invoke binding, rendering
every playing voice through true binaural HRTF (high-quality sound-object rendering) into a
private SDL2 output sink. The driver advertises a truthful capability set: playback, spatial
audio, and HRTF — the most complete HRTF driver in the codebase; no occlusion, environmental,
ambisonics, or streaming capability. Driver-owned buffers decode 16/32-bit PCM, downmix to
mono, and linearly resample to 44.1 kHz (the binaural path is mono-in) before the native
graph upload; voices are sound-object sources with PCM cursors that push one frame block per
driver `Update`; the listener wrapper tracks position/forward/up and pushes the head pose
(quaternion from forward/up) into the native. Where the linux-x64 native or an audio device is
absent, `Initialize` fails cleanly (returns `false`) and every driver surface stays safe.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen` | `ResonanceAudioDriver` (with `ISpatialAudioDriver` + `IHRTFDriver`), `ResonanceAudioDriverRegistration`, `ResonanceBuffer` (raw PCM and file-decoded via `Audio.Core`'s `DecoderFactory`), `ResonanceSource`, `ResonanceVoice`, `ResonanceListener`, and the internal `ResonanceNative` P/Invoke binding. |

The package targets `net10.0` and is MIT-licensed. It conveys **no native binary itself**:
`eng/inspect-package.py` forbids `runtimes/` and native payloads in module packages (see
Native libraries below); the Resonance Audio native is a tracked repository binary deployed
by consumers.

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` — `IAudioDriver`/`ISpatialAudioDriver`/`IHRTFDriver`, buffer/source/voice/listener contracts, settings, enums, and capability types (`HRTFMode`/`HRTFParams`).
- `HereticalSolutions.Audio.Core` — `DriverCatalog` (registration), `AudioException`/`AudioErrorCode` (native-call failure surface), and `DecoderFactory` (file format/duration probing behind `CreateBufferFromFile`).
- `HereticalSolutions.Logging.Interfaces` — the optional `ILogger` accepted by the `ResonanceAudioDriver(ILogger)` constructor.

Third-party (exact-pinned via central package management):

- `Silk.NET.SDL` `[2.23.0]` — the SDL2 bindings the driver's private output sink P/Invokes
  through (same exact pin as the landed DearImGui/SDL2/InputManagement.Silk/SteamAudio
  consumers; its `Ultz.Native.SDL` closure conveys the SDL2 natives). MIT.

## Native libraries

The driver P/Invokes the Resonance Audio C wrapper (`DllImport("resonanceaudio")`) and SDL2
(through `Silk.NET.SDL`).

- **Resonance Audio:** the tracked linux-x64 binary
  `lib/resonance-audio/2022.09/runtimes/linux-x64/native/libresonanceaudio.so` (Heretical fork
  build of the archived Google Resonance Audio SDK — thin C wrapper statically linked against
  the fork's static core; Apache-2.0; full provenance manifest at
  `lib/resonance-audio/2022.09/manifest.json`). Deploy it next to the application or on the
  loader search path (`LD_LIBRARY_PATH`). Where absent, `Initialize` catches
  `DllNotFoundException` and reports clean driver-inactive degradation. **linux-x64 only** —
  no Windows/macOS/mobile native exists (platform gap recorded in the manifest; the driver's
  `Info` still declares Windows+Linux per the source declaration).
- **SDL2:** supplied by `Silk.NET.SDL`'s `Ultz.Native.SDL` 2.32.10 runtimes assets, exactly
  as for the landed DearImGui and SDL2 driver modules.
- **Audio device:** `Initialize` additionally requires an audio device for the driver's
  private SDL2 sink; headless hosts (CI) get a clean `false` with logged diagnostics.

## Usage

Register the driver once at startup, then initialize it like any `IAudioDriver`:

```csharp
using HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen;

ResonanceAudioDriverRegistration.Register();
// ... or discover it through HereticalSolutions.Audio.Core.DriverCatalog.DiscoverDrivers()

var driver = new ResonanceAudioDriver(logger); // logger optional
if (driver.Initialize(new AudioSettings { SampleRate = 44100, BufferSize = 1024 }))
{
    var buffer = driver.CreateBuffer(pcmBytes, format);
    var source = driver.CreateSource(buffer);
    var voice = driver.PlayAt(source, position);
    driver.Update(deltaTime); // pump the native graph + sink; reaps finished voices
}
```

## Behavior notes

- `Info` declares `SupportedPlatforms` = Windows, Linux (the source declaration; only the
  linux-x64 native is tracked — the source PLAN docs record other-platform builds as on-demand
  fork builds that were never produced).
- Every voice renders in `RENDERING_BINAURAL_HIGH_QUALITY` mode regardless of
  `GlobalHRTFMode` (per-source render mode is fixed at creation, per the source comment).
- The driver renders the stereo mix per `Update` and queues it to the SDL2 sink with ~0.25 s
  of lead time (an 11025-frame queued threshold), reaping stopped voices each frame.
- `GlobalVolume` clamps to [0, 1] and pushes to the native master volume when initialized;
  voice volume clamps to [0, 1] and pitch to >= 0.01.
- Frozen-upstream feature gaps carried verbatim (disclosed, not fixed):
  `Set3DSourceAttenuation`/`Set3DSourceMinMaxDistance`/`Set3DSourceDoppler` are no-ops, voice
  velocity is stored but never pushed to the native, `EnableRoomEffects` is bound but never
  called, and the wrapper exposes no pitch API.
- No streaming buffers: `CreateStreamingBuffer` decodes the file through `DecoderFactory`
  like `CreateBufferFromFile` (source behavior, preserved).
- No occlusion, no environmental/ambisonics capability: those interfaces are not implemented
  (truthful `Capabilities` and `GetCapability<T>`).