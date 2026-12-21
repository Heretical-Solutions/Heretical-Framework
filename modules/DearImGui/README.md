# Heretical Solutions DearImGui

Engine-independent Dear ImGui integration for SDL2 software rendering on
`net10.0`: a per-controller ImGui context lifecycle with multi-context safety,
an SDL software-renderer draw path, and a rendering context that owns the
surface, software renderer, and font-atlas texture locally. The package has no
Unity coupling; it consumes three exact-pinned third-party runtime packages
(`ImGui.NET`, `Silk.NET.SDL`, `Silk.NET.Maths`) and conveys no first-party
module dependencies.

## Package

- `HereticalSolutions.DearImGui`: the three source types —
  `ImGuiCustomController` (creates and owns one ImGui context, applies the
  default dark style and font atlas, nulls the `.ini` file, exposes
  `MakeCurrent`/`Update`/`BeginFrame`/`Render`/`GetDrawData`/`Shutdown` with
  the multi-context safety the controller exists to provide),
  `ImGuiSDLRenderer` (loads the SDL API, wires controller + rendering context,
  clears frames, draws the mouse cursor, and transforms ImGui draw data into
  `SDL_RenderGeometryRaw` calls), and `ImGuiSDLRenderingContext` (owns the SDL
  surface, software renderer, and the locally cached font-atlas texture, with
  the context-bound `TexID` assignment that avoids the global current-context
  pitfall). It depends on `ImGui.NET` `[1.91.6.1]`, `Silk.NET.SDL` `[2.23.0]`,
  and `Silk.NET.Maths` `[2.23.0]` at `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.DearImGui` is unchanged from the pinned source (no
generation suffix to strip; D-015 not applicable). The only migration change is
the strip of the Unity-only `#if UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX`
proxy-loader conditional from `ImGuiSDLRenderer` (dead code under `net10.0`;
the referenced `HereticalSolutions.SilkNETExtensions.Linux` package is not
landed and is a Unity-only conditional dependency, never a hard dependency of
this module); see the dossier.

## Example

```csharp
using HereticalSolutions.DearImGui;

using ImGuiNET;

var controller = new ImGuiCustomController(1280, 720);
var renderer = new ImGuiSDLRenderer();
var renderingContext = new ImGuiSDLRenderingContext();

renderer.InitializeContext(renderingContext, controller, 1280, 720);

controller.Update(1f / 60f, 1280, 720);
controller.BeginFrame();
ImGui.Text("Hello, Dear ImGui!");
renderer.DrawCursor(controller);
controller.Render();
renderer.ClearFrame(controller, renderingContext);
renderer.Render(
    renderingContext.SoftwareRenderer,
    renderingContext.Surface,
    controller.GetDrawData());

// On teardown:
renderer.Shutdown(renderingContext);
controller.Shutdown();
```

In a real application the SDL window/event loop drives `Update`, the frame
calls above, and `Shutdown` on window close; the software renderer and surface
are headless-safe (no display or GPU required for construction, atlas feeding,
and draw-data submission).

## Scope

This module is the engine-independent `Assets/Scripts/Framework/DearImGui`
folder: one package inside the single module `modules/DearImGui`. The sibling
`DearImGui.Unity` UPM adapter and the `SilkNETExtensions.Linux` module are
separate, unmigrated candidates. The third-party closure is exact-pinned in the
root `Directory.Packages.props`; license texts and the transitive inventory are
recorded in `THIRD_PARTY_NOTICES.md` and
`docs/migration/third-party-ledger.md`.

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/DearImGui
```

Builds the package on `net10.0`, runs the authored headless tests (ImGui
context lifecycle, multi-context isolation, SDL surface/renderer/font-atlas
ownership, and the real draw path through `RenderGeometryRaw`), and inspects
package/provenance. This package has no automated consumer case: its closure
includes third-party packages the feed-free local consumer restore cannot
resolve, so consumer verification is deferred to the publication pipeline (the
`HereticalSolutions.Persistence.JSON` precedent). See the
[module dossier](../../docs/migration/modules/dearimgui.md).