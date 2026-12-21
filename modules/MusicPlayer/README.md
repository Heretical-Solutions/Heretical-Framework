# HereticalSolutions.MusicPlayer

Engine-independent music player for Heretical Framework: the `IAudioPlayer` playback contract
with waveform/FFT visualization data, the MathNet.Numerics FFT analyzer, WAV/OGG/MP3 PCM
decoding, and the OpenAL-Soft-backed player implementation. Migrated from the Unity source's
`Assets/Scripts/Framework/Music player` module.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.MusicPlayer` | `IAudioPlayer`, `IFFTAnalyzer`, `FFTAnalyzer`, `AudioDecoder`, `AudioFormatInfo`, `EAudioEngines`, `AudioPlayerOpenALSoft`. |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party (coordinated `0.1.0-alpha.1`):

- `HereticalSolutions.Logging.Interfaces` — `ILogger`/`ESeverity`/`ILogStatement`, accepted by
  the analyzer and player constructors.

Third-party (exact pins, all already landed for `Audio.Core`/`Audio.Drivers.OpenALSoft` — this
module is an additional consumer, no new pins):

- `MathNet.Numerics` `[5.0.0]` — FFT behind `FFTAnalyzer` (`Fourier.Forward`, `Complex32`).
- `NVorbis` `[0.10.5]` — OGG Vorbis decoding behind `AudioDecoder` (`VorbisReader`).
- `NLayer` `[1.16.0]` — MP3 decoding behind `AudioDecoder` (`MpegFile`).
- `Silk.NET.OpenAL` `[2.23.0]` — OpenAL bindings behind `AudioPlayerOpenALSoft`
  (`AL`/`AudioContext`/`BufferFormat`). The package bundles no native OpenAL binaries — a
  host-provided OpenAL native (e.g. system OpenAL Soft) is required for real playback; the
  player reports not-initialized rather than faking success when no device is available.

NAudio and MiniAudioSharp are **not** referenced: the source's NAudio and MiniAudio players are
fully commented-out dead code at the pin, and NAudio playback is Windows-only. See the module
dossier ([docs/migration/modules/music-player.md](../../docs/migration/modules/music-player.md))
for the verified provenance record and the platform-gated gap.

## Example

```csharp
using HereticalSolutions.MusicPlayer.Audio;
using HereticalSolutions.Logging; // any ILogger implementation

var logger = /* ILogger instance */;

var player = new AudioPlayerOpenALSoft(logger);

if (!player.Initialize())
{
    // No native OpenAL library or audio device — the player stays
    // uninitialized and every method degrades safely.
}

if (player.LoadAudioFile("track.wav"))
{
    player.Play();

    float[] spectrum = player.FFTData;        // fftSize/2 normalized bins
    float[] waveform = player.GetWaveformData(1024); // downsampled peaks
}

player.Dispose();
```

`AudioDecoder` is also usable standalone for format inspection:

```csharp
AudioFormatInfo info = AudioDecoder.DecodeWavFile("track.wav");
// info.Channels / info.SampleRate / info.BitsPerSample / info.Format / info.Data
```

## Scope

- The four source backend players other than OpenAL-Soft (`AudioPlayerMiniAudio`,
  `AudioPlayerNAudio`, `AudioPlayerSDLAudio`, `AudioPlayerSteamAudio`) are 100%
  commented-out dead WIP at the pin and are excluded; `EAudioEngines` still lists them as
  engine identifiers (source fidelity).
- `Music player.Unity` is a separate UPM candidate and is not part of this package.
- NAudio-backed playback is a Windows-only platform-gated gap (deferred; see dossier).

## Verification

```bash
python3 eng/verify-module.py modules/MusicPlayer
python3 eng/import-module.py modules/MusicPlayer --verify \
  --source "<unity-source-repo>"
dotnet test modules/MusicPlayer/tests/HereticalSolutions.MusicPlayer.Tests \
  --configuration Release
```

The player integration suite skips cleanly on hosts without a native OpenAL library or device.