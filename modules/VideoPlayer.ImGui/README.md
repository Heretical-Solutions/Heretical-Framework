# HereticalSolutions.VideoPlayer.ImGui

Engine-independent ImGui video player content for the Heretical Framework: the fit-mode
enum (`EVideoFitMode`), the pure region/UV fit math (`VideoFitUtility` — letterbox,
stretch, crop, no ImGui or engine dependency, fully unit-tested), and the events-driven
content surface `VideoPlayerContent` (title bar, video area, transport, rate, progress,
volume, loop, fit selector, track selectors, playlist, load button, status line) with its
host options `VideoPlayerContentOptions` — binding the already-landed
`HereticalSolutions.VideoPlayer.Interfaces` contracts. Pure C# + ImGui.NET: the content
never polls (display state is cached from `IVideoPlayer` events), never creates an ImGui
context (the host does), and carries no engine reference of any kind.

## Package

- Package ID: `HereticalSolutions.VideoPlayer.ImGui`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1`
  (first-party), `ImGui.NET` `[1.91.6.1]` (third-party, MIT — resolved as a declared
  dependency, never conveyed in this package; the same exact pin the `DearImGui` module
  introduced)
- License: MIT (first-party code)

Contains the source `VideoPlayerV2.ImGui` folder (4 `.cs` files at the pinned revision):
`EVideoFitMode`, `VideoFitUtility`, `VideoPlayerContent`, and
`VideoPlayerContentOptions`. It does not contain the contracts (landed separately as
`HereticalSolutions.VideoPlayer.Interfaces`), the player core (`HereticalSolutions.VideoPlayer`),
the Unity ImGui adapter (`VideoPlayer.Unity.ImGui`, a separate UPM candidate that consumes
this package), the `.Editor`/`.Unity` folders, the legacy `Video player` family (excluded per
D-007), the source `.asmdef`, or `.meta` files.

The source folder/assembly family carried a generation suffix; per D-015 the landed
namespace is `HereticalSolutions.VideoPlayer.ImGui` (original identifiers remain only in
`sourcePath`/provenance — see the dossier).

## Example

```csharp
using HereticalSolutions.VideoPlayer;
using HereticalSolutions.VideoPlayer.Factories;
using HereticalSolutions.VideoPlayer.ImGui;
using HereticalSolutions.VideoPlayer.Playlist;

var player = VideoPlayerFactory.Create(LibVLCBackendFactory.CreateBackend());
var playlist = new VideoPlaylist();

// The host owns the IVideoTextureSource (texture upload bookkeeping) and the ImGui
// context; the content renders and drives the player/playlist from events.
var content = new VideoPlayerContent(player, playlist, textureSource);
content.Draw(renderModeWindow: true); // host calls this every frame
```

`VideoPlayerContent.Dispose()` detaches the cached event subscriptions on teardown. The
`VideoPlayerContentOptions.OpenFileCallback` seam lets a host supply its own file picker;
when null the load button renders disabled with a tooltip.

## Scope

This package is the ImGui integration of family inventory B.5: the engine-free content
family over the landed player contracts. It is the prerequisite for the Unity ImGui
adapter candidate; the adapter's renderers/window host the content but own no content
logic. There is no DI binder in the source family (D-017 binder-less). The package
conveys no native binaries: `ImGui.NET`'s bundled native `cimgui` payloads arrive only as
the declared package's `runtimes` assets, resolved by consumers from the feed (the
DearImGui pattern).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/VideoPlayer.ImGui
```

Builds the package on `net10.0`, runs the re-hosted test suite (14 tests: the fit-math
matrix over all three fit modes plus the headless content draw-state tests over the real
playlist and the real player on the mock backend), inspects package/provenance, and
verifies the import hashes against the pinned source revision. The third-party closure
(`ImGui.NET`) follows the DearImGui/VideoPlayer precedent: no automated consumer case;
consumer verification is deferred to the publication pipeline.

See the [module dossier](../../docs/migration/modules/videoplayer-imgui.md).