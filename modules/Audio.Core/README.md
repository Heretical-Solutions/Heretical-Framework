# HereticalSolutions.Audio.Core

Engine-independent audio core for Heretical Framework: the driver-agnostic audio engine
(settings-driven driver selection, voice pooling, ref-counted buffer caching, and a decoupled
event hub), PCM WAV/MP3/OGG file decoding, FFT and waveform analysis, and the distance/Doppler/
alignment math helpers.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Audio.Core` | `AudioEngine` (driver discovery/selection/switching, playback, per-frame update), `VoicePool`, `BufferCache`, `AudioEventHub`, `DriverCatalog`/`DriverSelector`, the `WavDecoder`/`Mp3Decoder`/`OggDecoder` + `DecoderFactory` decoding stack, `MathNetFFTAnalyzer`/`WaveformAnalyzer`, `AudioMath`, and the `AudioException`/`AudioErrorCode` error surface. |

The package targets `net10.0` and is MIT-licensed.

## Dependencies

First-party:

- `HereticalSolutions.Audio.Interfaces` (`IAudioDriver`, `IVoice`, `ISource`, `IBuffer`,
  settings/capability contracts; owner-confirmed D-026 target name). **Merge-order
  dependency**: this module is landed in parallel with the contracts module; the
  ProjectReference targets
  `modules/Audio.Interfaces/src/HereticalSolutions.Audio.Interfaces/`. This branch builds
  only after that landing merges (see the module dossier).
- `HereticalSolutions.Logging.Interfaces` (`ILogger`, accepted by the `AudioEngine` constructor).

Third-party (all MIT; exact-pinned via central package management, license texts under
`licenses/` at the repository root):

- `MathNet.Numerics` `[5.0.0]` — FFT (`IntegralTransforms.Fourier`) behind `MathNetFFTAnalyzer`.
- `NLayer` `[1.16.0]` — MP3 decoding behind `Mp3Decoder`.
- `NVorbis` `[0.10.5]` — OGG Vorbis decoding behind `OggDecoder`.

There is no DI binder: the source family declares none, so the module is binder-less (D-017).
Drivers sit above this package (Lego layering) and register themselves through
`DriverCatalog.RegisterDriverType`; the catalog ships empty.

## Example

```csharp
using HereticalSolutions.Audio;
using HereticalSolutions.Audio.Core;

// Decode a PCM WAV file through the factory.
IBufferContent content = DecoderFactory.Decode("voice.wav");

// Analyse a window with the FFT analyzer (power-of-two size).
using var fft = new HereticalSolutions.Audio.Core.Analysis.MathNetFFTAnalyzer(1024);
float[] spectrum = fft.Analyze(content.Samples);

// Route playback through an engine bound to a registered driver.
// (Drivers register themselves; see DriverCatalog.)
var settings = new AudioSettings { PreferredDriverName = "MyDriver" };
using var engine = new AudioEngine(settings);
```

## Scope

The imported source keeps its `HereticalSolutions.Audio.Core` / `.Analysis` namespaces
(identities already version-suffix-free; no D-015 strip was needed). The source
`Audio.Tests` fixture is blocked on the unmigrated `Audio.Drivers.Null` module; the authored
test suite replaces it with stub-driver equivalents. Carried source quirks are disclosed in the
module dossier (buffer-cache eviction dead path, voice-pool 2D/3D reset asymmetry, the unused
`ILogger` field on `AudioEngine`).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Audio.Core
```

Builds the package and test project under locked restore, runs the authored tests, inspects the
package, and verifies provenance. Consumer-closure verification is deferred for this module
because its third-party dependencies are not resolvable from the local package feed (the spec is
in the dossier).

See the [module dossier](../../docs/migration/modules/audio-core.md) and
[verification evidence](../../docs/migration/modules/audio-core-verification.md).