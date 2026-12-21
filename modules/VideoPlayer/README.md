# HereticalSolutions.VideoPlayer

Engine-independent video player core for the Heretical Framework: the player state machine
that owns all playback policy (transitions, looping, reconnect, track-selection mapping),
the ordered playlist, the factory entry points, the internal support types (frame-rate
meter, pinned frame ring buffer, owner-thread marshaller, stats implementation, and the
scripted mock backend used by tests), and the LibVLCSharp decode backend with its
native-library bridge — binding the already-landed `HereticalSolutions.VideoPlayer.Interfaces`
contracts.

## Package

- Package ID: `HereticalSolutions.VideoPlayer`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1`
  (first-party), `LibVLCSharp` `[3.9.7.1]` (third-party, LGPL-2.1-or-later — the C#
  binding for libVLC; resolved as a declared dependency, never conveyed in this package)
- License: MIT (first-party code)

Contains the source `VideoPlayerV2` folder (14 `.cs` files at the pinned revision):
`VideoPlayer` (the state machine), `Exceptions/VideoLoadException`,
`Factories/VideoPlayerFactory` + `Factories/LibVLCBackendFactory`,
`Internal/` (`FrameRateMeter`, `FrameRingBuffer`, `MainThreadMarshaller`,
`MockVideoPlayerBackend`, `VideoPlayerStatsImpl`), `LibVLC/` (`LibVLCCapabilities`,
`LibVLCRuntimeProbe`, `LibVLCSharpBridge`, `LibVLCVideoPlayerBackend`), and
`Playlist/VideoPlaylist`. It does not contain the contracts (landed separately as
`HereticalSolutions.VideoPlayer.Interfaces`), the `.Editor`/`.ImGui`/`.Unity`/`.Unity.ImGui`/
`.Unity.ImGui.Editor` folders, the V1 `Video player` family (excluded per D-007), the
source Markdown/JSON sidecars, `.meta` files, or the source `.asmdef`.

The source namespaces `HereticalSolutions.VideoPlayer.V2[.*]` carried a generation suffix;
per D-015 the landed namespaces are `HereticalSolutions.VideoPlayer[.*]` (original
identifiers remain only in `sourcePath`/provenance — see the dossier).

## Native libVLC resolution

`LibVLCSharp` is a managed binding only — it ships no native binaries. The backend needs
a native libVLC at runtime, resolved by `LibVLCSharpBridge` from the caller-supplied
candidate directories plus conventional bundle locations and system paths:

- **Linux:** system libVLC (`libvlc.so.5`/`libvlccore.so.9` on the loader path — e.g.
  `sudo apt install vlc libvlc-dev`), or a manual bundle placed in a probed directory.
  There is no official Linux VideoLAN NuGet.
- **Windows/macOS:** the official `VideoLAN.LibVLC.Windows` / `VideoLAN.LibVLC.Mac`
  NuGet packages supply the native trees; a host passes the extracted directory through
  `candidateLibraryDirs`.
- The product package conveys no native binaries; native libVLC deployment is the host's
  responsibility.

## Example

```csharp
using HereticalSolutions.VideoPlayer;
using HereticalSolutions.VideoPlayer.Factories;

var backend = LibVLCBackendFactory.CreateBackend();
var player = VideoPlayerFactory.Create(backend);

await player.InitializeAsync();
await player.LoadAsync(VideoSource.FromPath("/path/to/clip.mp4"));

player.Play();
player.Pump(); // drains marshalled backend notifications on the owner thread
```

## Scope

This package is the VideoPlayer core of family inventory B.5: the engine-free state
machine and the LibVLC decode backend. The ImGui, Unity, and editor adapters are separate
future UPM/NuGet candidates. There is no DI binder in the source family (D-017
binder-less). The `MockVideoPlayerBackend` ships with the package exactly as the source
ships it (the test seam the factory documents); the capability-gated LibVLC smoke tests
skip themselves on machines without a native libVLC.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/VideoPlayer
```

Builds the package on `net10.0`, runs the re-hosted test suite (67 tests: the state
matrix, load/loop/reconnect/track-selection behavior, playlist, config, frame-rate meter,
and the capability-gated LibVLC smoke suite), inspects package/provenance, and verifies
the import hashes against the pinned source revision. The third-party closure
(`LibVLCSharp`) follows the DearImGui/Physics.Jolt.Primitives/Networking.LiteNetLib
precedent: no automated consumer case; consumer verification is deferred to the
publication pipeline.

See the [module dossier](../../docs/migration/modules/video-player-core.md).