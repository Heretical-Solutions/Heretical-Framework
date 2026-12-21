# HereticalSolutions.VideoPlayer.Interfaces

Engine-independent contracts for the Heretical Framework video-player family: the player,
decode-backend, capability, stats, playlist, and texture-source contracts, the
lifecycle-state/source-kind/pixel-format enums, the frame/track/source value carriers, the
event payloads, and the player configuration — the contract surface the core and the
backends bind to.

## Package

- Package ID: `HereticalSolutions.VideoPlayer.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only
- License: MIT (first-party code)

Contains the source `VideoPlayerV2.Interfaces` folder (21 `.cs` files at the pinned
revision): the root contracts and carriers (`IVideoPlayer`, `IVideoPlayerBackend`,
`IVideoPlayerCapabilities`, `IVideoPlayerStats`, `IVideoPlaylist`, `IVideoTextureSource`,
`EVideoPlayerState`, `EVideoSourceKind`, `EVideoPixelFormat`, `VideoSource`, `TrackInfo`,
`VideoFrameInfo`, `VideoFrameHandle`, `VideoPlayerConfiguration`), and `Events/` (the seven
payload types `BackendErrorEventArgs`, `BufferingEventArgs`, `FramePresentedEventArgs`,
`VideoLoadedEventArgs`, `VideoPlayerErrorEventArgs`, `VideoPlayerStateChangedEventArgs`,
`VideoTrackChangedEventArgs`). It does not contain the core player (`VideoPlayerV2`, with
its LibVLCSharp backend — a separate future decision), the core tests, the
`.Editor`/`.ImGui`/`.Unity`/`.Unity.ImGui`/`.Unity.ImGui.Editor` folders, the V1 `Video
player` family (excluded per D-007), `.meta` sidecars, or the source `.asmdef`.

The source namespace `HereticalSolutions.VideoPlayer.V2` carried a generation suffix; per
D-015 the landed namespace is `HereticalSolutions.VideoPlayer` (original identifiers remain
only in `sourcePath`/provenance — see the dossier).

## Example

```csharp
using HereticalSolutions.VideoPlayer;

VideoSource source = VideoSource.FromUri("rtsp://camera.example/stream1");

if (source.IsNetwork)
{
    var configuration = VideoPlayerConfiguration.Default();
    configuration.ReconnectOnStreamLoss = true;
    configuration.Validate();
}
```

## Scope

This package is the contracts boundary of the VideoPlayer family (family inventory B.5):
the source interfaces folder is imported as its own top-level module, and the future core
(`HereticalSolutions.VideoPlayer`) and its backends reference it. The package is
contract-only — no concrete implementation of any contract lives here (pinned by the
authored contract-shape tests). There is no DI binder in the source family (D-017
binder-less). The LibVLCSharp-based core is intentionally not part of this module; its
migration is a separate future decision.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/VideoPlayer.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (35 tests: reflection
contract-shape pins for the six contracts plus the source/enum/payload behavior contracts),
inspects package/provenance, verifies the import hashes against the pinned source revision,
and runs the clean-consumer case (the package closure is first-party-free: exactly this
package).

See the [module dossier](../../docs/migration/modules/videoplayer-interfaces.md).