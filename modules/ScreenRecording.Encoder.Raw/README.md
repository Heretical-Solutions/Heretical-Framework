# HereticalSolutions.ScreenRecording.Encoder.Raw

Gate-free, engine-independent screen-recording encoder backend for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.ScreenRecording.Encoder.Raw`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.ScreenRecording.Interfaces` (first-party contracts only; BCL otherwise)
- License: MIT

Writes an **uncompressed** RIFF/AVI container: raw video frames (BI_RGB) and,
when initialized with audio, uncompressed 16-bit PCM. It implements the
screen-recording encoder contracts (`IMuxingEncoder`, `IMuxingEncoderFactory`,
`IRecordingCapabilities`) with BCL code only — **no native libraries, no
third-party codecs, no FFmpeg**. This is the backend that lets the recorder
produce real output with no distributable-dependency gate.

## Contents

- `RawMuxingEncoder` — the `IMuxingEncoder` that writes the AVI container:
  RIFF/AVI (`avih`/`strh`/`strf`/`strd`-free) with a `movi` chunk list
  (`00db` video, `01wb` audio), an `idx1` index, and size/length patches applied
  in `FinalizeAsync`.
- `RawMuxingEncoderFactory` — the `IMuxingEncoderFactory` that creates encoders.
- `RawRecordingCapabilities` — an honest `IRecordingCapabilities`. **It
  implements no compressed codec**, so `Codecs` is empty and audio is PCM only.

## Honesty

`IRecordingCapabilities` must never advertise unimplemented features. The
`VideoCodec` enum has no uncompressed member, so this backend reports an
**empty** `Codecs` list rather than claim VP9/AV1/H.264 support it does not
have. `AudioCodecs` is `{ PCM }` only. Output files are large by nature.

## Example

```csharp
using HereticalSolutions.ScreenRecording;
using HereticalSolutions.ScreenRecording.Encoder.Raw;

var factory = new RawMuxingEncoderFactory();
IMuxingEncoder encoder = factory.Create("session.avi");
await encoder.InitializeAsync(new EncoderConfig(1920, 1080, 60, VideoCodec.VP9, PixelFormat.BGRA32, 0, false, 0), ct);
// ... EncodeAsync(frame, ct) per captured frame ...
await encoder.FinalizeAsync(ct);
await encoder.DisposeAsync();
```

## Scope

This is the first concrete, gate-free encoder backend under the
`IMuxingEncoderFactory` seam. It is authored against the already-landed
`HereticalSolutions.ScreenRecording.Interfaces` contracts; it does not port the
FFmpeg encoder family (which remains a separate, license-gated candidate). The
Unity composer and UI composition layers are separate follow-up candidates.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ScreenRecording.Encoder.Raw
```

Builds the package on `net10.0`, runs the headless container-byte tests, inspects
package/provenance, and compiles a consumer with the exact declared closure.

See the [module dossier](../../docs/migration/modules/screenrecording-encoder-raw.md).
