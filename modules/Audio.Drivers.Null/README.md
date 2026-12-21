# HereticalSolutions.Audio.Drivers.Null

Engine-independent null (test) audio driver for Heretical Framework: an honest
no-device driver over the full landed audio contract surface —
`IAudioDriver` + `ISpatialAudioDriver` + `IExternalVoiceSourceDriver`. It
simulates playback state and timing instead of touching an audio device:
voices track `Playing`/`Paused`/`Stopped` and advance `ElapsedTime` on
`Update`; one-shot voices stop themselves at the end of their buffer, looped
voices wrap, and unbounded external (pushed-PCM) streams run until stopped.
It ships its driver-catalog registration, an external voice source, a listener
pose holder, and buffer/source/voice templates. The driver's defining property
is that it carries **no native payload and no third-party dependencies** — the
whole point of a null driver.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Drivers.Null` | `NullDriver` (initialization lifecycle, synthetic `null-device` enumeration, clamped `GlobalVolume`, 128-voice cap, simulated `Update`, spatial 3D setters, external-voice-source creation), `NullDriverRegistration` (idempotent catalog registration), `NullExternalVoiceSource` (queued-PCM external voice source with push/flush), `NullListener` (pose holder), `NullSource` (source template), `NullVoice` (simulated voice), and `NullBuffer`/`NullStreamingBuffer` (declared in `NullDriver.cs`). |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party only:

- `HereticalSolutions.Audio.Interfaces` (`IAudioDriver`, `ISpatialAudioDriver`,
  `IExternalVoiceSourceDriver`, `IExternalVoiceSource`, `ISource`, `IVoice`,
  `IListener`, `IBuffer`, `IStreamingBuffer`, and the settings/capability
  types).
- `HereticalSolutions.Audio.Core` (`DriverCatalog` for registration).
- `HereticalSolutions.Logging.Interfaces` (`ILogger`, accepted by the optional
  `NullDriver` constructor; every use is null-guarded).

No third-party dependencies; no native binaries.

## Example

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;
using HereticalSolutions.Audio.Drivers.Null;

NullDriverRegistration.Register();

using var driver = new NullDriver();
if (driver.Initialize(new AudioSettings { SampleRate = 44100 }))
{
    var format = new BufferFormat { SampleRate = 44100, Channels = 1, BitDepth = 16, DataSize = 44100 * 2 };
    var buffer = driver.CreateBuffer(new byte[format.DataSize], format, "tone");
    var source = driver.CreateSource(buffer, "tone");
    using var voice = driver.Play(source);

    // Drive the simulation from the game loop: one-shot voices stop at the
    // end of their buffer, looped voices wrap, external streams run until stopped.
    driver.Update(deltaTime);
}
```

External (pushed-PCM) voice sources — e.g. voice chat — are created through
the `IExternalVoiceSourceDriver` facet:

```csharp
var chat = driver.CreateExternalVoiceSource("chat");
chat.PushPcm(pcmSamples, frameCount, format);
using var voice = chat.Play();   // unbounded: runs until stopped
chat.Flush();
```

## Migration notes

Source namespace `HereticalSolutions.Audio.Drivers.Null` is unchanged from the
pinned source (no generation suffix to strip; D-015 not applicable, token-level
residue check zero), and all six source files plus the carved-out source test
fixture land byte-identical to the pin (D-049 no-op; zero rung/decision/
campaign vocabulary). The source null driver targets the same contract surface
the landed `Audio.Interfaces` stack provides — verified member-by-member, with
no adaptation required. The source's known test-driver quirks (the asymmetric
play/source guards, the ignored `VoicePlaybackSettings.Mode`, the PingPong-as-
Loop simulation, the silence `CreateBufferFromFile` stub, and the un-modeled
underrun) are carried verbatim and disclosed in the module dossier — see
`docs/migration/modules/audio-drivers-null.md`.