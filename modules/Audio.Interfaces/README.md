# HereticalSolutions.Audio.Interfaces

Engine-independent contracts for the Heretical Framework audio stack.

## Package

- Package ID: `HereticalSolutions.Audio.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL-only: `System`, `System.Collections.Generic`, `System.Numerics`)
- License: MIT

Contains the audio contract surface: the driver lifecycle and capability-resolution contract
(`IAudioDriver` — initialize/shutdown/update, buffer/source/listener factories, `GetCapability<T>()`),
the playback contracts (`ISource`, `IVoice`, `IListener`), the buffer contracts (`IBuffer`,
`IStreamingBuffer`, `IAmbisonicBuffer`, `ICaptureStream`), the capability interfaces
(`IAudioPlaybackDriver`, `ISpatialAudioDriver`, `IHRTFDriver`, `ICustomHRTFDriver`,
`IOcclusionDriver`, `IEnvironmentalDriver`, `IAmbisonicsDriver`, `IStreamingDriver`,
`IDecodingDriver`, `IAnalysisDriver`, `IMixingGraphDriver`, `IMultiChannelDriver`,
`IDeviceEnumerationDriver`, `ILoopbackDriver`, `IExternalVoiceSource`,
`IExternalVoiceSourceDriver`), the analysis/mixing/environmental/HRTF types
(`IFFTAnalyzer`, `IWaveformAnalyzer`, `IMixerNode`, `IEffectNode`, `IReverbZone`,
`IAcousticSpace`, `IHRTF`, `IHRTFLoadResult`), the settings/info/stats value models, and the
eleven enums (`AudioDriverCapabilities`, `DistanceModel`, `HRTFMode`, `PlaybackMode`,
`AudioPlaybackState`, `VoiceState`, `BufferState`, `AudioFormat`, `AudioBackend`, `EffectType`,
`AmbisonicOrder`). It does not contain the audio engine, any driver implementation, the Unity
integration, `.meta` files, or asmdefs.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Audio;

// `driver` comes from an audio implementation/driver package.
driver.Initialize(new AudioSettings { MaxVoices = 32, SampleRate = 44100 });

ISpatialAudioDriver spatial = driver.GetCapability<ISpatialAudioDriver>();
IBuffer buffer = driver.CreateBuffer(audioData, new BufferFormat { SampleRate = 44100, Channels = 2, BitDepth = 16 });
ISource source = driver.CreateSource(buffer, "music");
IListener listener = driver.CreateListener(Vector3.Zero, Vector3.Forward, Vector3.Up);

IVoice voice = spatial != null
    ? source.PlayAt(Vector3.UnitX)
    : source.Play();
driver.Update(1f / 60f);
```

## Scope

This package is the contracts boundary of the Audio family (D-026/D-027, D-101): the source
`Audio.Abstractions` folder is imported as its own top-level module named `Audio.Interfaces`,
because D-026 prohibits the `.Abstractions` package suffix and maps this exact folder to the
target `Audio.Interfaces` name (owner-confirmed for the 2026-12-14 batch). The source namespace
`HereticalSolutions.Audio` carries no generation suffix, so no rename was applied inside the
files; original identifiers remain only in `sourcePath`/provenance (see the dossier). The
`Audio.Core` engine, the native driver packages (MiniAudio, OpenAL Soft, SDL2, SoLoud, Steam
Audio), `Audio.ControlBoard`, `Audio.Tests`, `Audio.NuGetSetup`, and the SpatialAudio family are
separate later migration candidates. There is no DI binder in the source contracts (D-017
binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Audio.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance,
and compiles an interface-only consumer with the exact declared closure (this package alone).

See the [module dossier](../../docs/migration/modules/audio-interfaces.md).