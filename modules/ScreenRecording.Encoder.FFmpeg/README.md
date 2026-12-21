# HereticalSolutions.ScreenRecording.Encoder.FFmpeg

Engine-independent screen-recording muxing encoder backend for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.ScreenRecording.Encoder.FFmpeg`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.ScreenRecording.Interfaces` and
  `HereticalSolutions.Logging.Interfaces` (first-party contracts only; BCL otherwise)
- License: MIT (the package's own code)

Implements the screen-recording encoder seam (`IMuxingEncoder`/`IVideoEncoder`)
over the first-party `ffmpeg_wrapper` C native and the pinned FFmpeg 8.1.2
LGPL-shared bundle. It encodes video (VP9/AV1/H.264/H.265/VP8 via the bundled
codecs) and, when initialized with audio, muxes an AAC audio track into the same
container, interleaved by shared-clock PTS.

**The package carries no native payload.** The FFmpeg shared libraries are
*attachable*: they are downloaded as plain files into a plain folder by the
bootstrapper (Unity: `Assets/Plugins/FFmpeg/<rid>/`), verified per file against
`content/ffmpeg-manifest.json`, and can be replaced by end users. No NuGet
package conveys them.

## Contents

- `FFmpegVideoEncoder` — the `IMuxingEncoder`. Passes each frame/buffer's real
  PTS straight through (no frame-counter fabrication), pins buffers only for the
  duration of each native call, and writes the container trailer in
  `FinalizeAsync` so the output file is valid before `StopAsync` returns.
- `FFmpegWrapperNative` — P/Invoke bindings over the `ffmpeg_wrapper` C native
  (version exports, encoder probe, encoder create/encode/finalize/destroy).
- `FFmpegEnvironment` — runtime validation: wrapper loadability, ABI major
  match against `ExpectedAbi` (avcodec 62, avformat 62, avutil 60, swscale 9,
  swresample 6), required-encoder presence (`libvpx-vp9`), and **GPL-absence
  enforcement** (`libx264`/`libx265` must be absent; validation throws when they
  are present).
- `FFmpegLibraryVersions` — packed FFmpeg version integers with major decoding.
- `Bootstrap/FFmpegBootstrapper` — downloads (or reuses a cached archive),
  verifies archive and per-file SHA-256, extracts, and (on Linux) recreates the
  soname symlink chain. Idempotent.
- `Bootstrap/FFmpegManifest` — serializable model of `content/ffmpeg-manifest.json`.

## Native wrapper (first-party)

`native/ffmpeg_wrapper/` holds the first-party C wrapper source
(`ffmpeg_wrapper.c`/`.h`, `build.sh`, `README.md`, `CROSS_COMPILE.md`). It is
**source, not a committed binary**: build it against the attached FFmpeg shared
libraries with the recorded command:

```sh
cd native/ffmpeg_wrapper
./build.sh                                        # current platform (RID=linux-x64 by default)
RID=win-x64 TARGET=windows ./build.sh             # Windows cross-compile (MinGW-w64)
```

The script locates the attached FFmpeg shared libraries and headers through the
`FFMPEG_PLUGINS_ROOT` override (a folder directly containing `<rid>/lib`), by
walking up for `Plugins/FFmpeg/<rid>/lib`, or via system pkg-config as a last
resort.

The wrapper links `-lavcodec -lavformat -lavutil -lswscale -lswresample` with
`-Wl,-rpath,$ORIGIN` so it resolves the sibling FFmpeg libraries in the same
folder. The embedded `README.md`/`CROSS_COMPILE.md` predate the pinned
lgpl-shared election (they reference FFmpeg 8.0 and `gpl-shared` downloads);
they are retained as imported source provenance — this README and the module
migration record are authoritative.

## Unity consumer setup

1. Install the project-level NuGet packages first (Option-C recipe):
   `HereticalSolutions.ScreenRecording.Interfaces`, `HereticalSolutions.ScreenRecording`,
   and this package at `0.1.0-alpha.1`.
2. Install the `com.hereticalsolutions.screenrecording.unity.coreclr` and
   `com.hereticalsolutions.screenrecording.unity.editor` UPM adapters.
3. Copy `content/ffmpeg-manifest.json` into the Unity project at
   `Assets/Plugins/FFmpeg/ffmpeg-manifest.json`.
4. Run the editor menu **Tools > Heretical Solutions > Screen Recording > FFmpeg
   > Install/Repair FFmpeg (this platform)** to download and verify the pinned
   bundle for the current platform.

## Tests and verification scope

The test suite is headless: manifest-model consistency against the committed
manifest (ABI majors, RID set, archive types, encoder-probe GPL-absence
contract), environment-absence behaviour, bootstrapper verify/extract logic over
synthetic archives (no network), encoder guard paths, and the pinning helper.

The real native encode path — ABI match, encoder probes, GPL-absence enforcement
on an actual bundle, and a real recorded file — requires the attachable FFmpeg
libraries plus the built wrapper and is **owner-gated**; it is not exercised by
CI. See the module dossier for the pending verification steps.
