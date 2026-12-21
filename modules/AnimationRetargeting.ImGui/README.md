# HereticalSolutions.AnimationRetargeting.ImGui

Engine-independent ImGui.NET retargeting-workbench content for the Heretical Framework: the
headless workbench state (`WorkbenchState` plus the skeleton/track/mapping-row/pass entry
POCOs), the tab state machine (`EWorkbenchTab`/`WorkbenchTabState`), the pass-list and
curves-tab bookkeeping (`PassListBookkeeping`, `CurvesTabBookkeeping`/`CurvesTabState`/
`CurveKeyRow`), confidence colors (`ConfidenceColors`), the validation summary builder
(`ValidationSummary`/`EValidationStatus`/`ValidationSummaryState`), and the workbench tab
rendering (`WorkbenchDraw`, `MappingTableDraw`, `CurvesTabDraw`) — binding the already-landed
`HereticalSolutions.AnimationRetargeting` retargeting core and
`HereticalSolutions.AnimationRetargeting.Interfaces` contracts. The engine-free intent seam
`IWorkbenchCommands` is the contract the Unity editor implements (the editor mirrors its
session into `WorkbenchState` and applies the intents the content issues). Pure C# +
ImGui.NET: the content never creates an ImGui context (the host does), carries no engine
reference of any kind, and keeps every piece of testable logic in plain classes — ImGui's
native entry points dereference the current context and cannot run headless.

## Package

- Package ID: `HereticalSolutions.AnimationRetargeting.ImGui`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.AnimationRetargeting.Interfaces` +
  `HereticalSolutions.AnimationRetargeting` `0.1.0-alpha.1` (first-party), `ImGui.NET`
  `[1.91.6.1]` (third-party, MIT — resolved as a declared dependency, never conveyed in
  this package; the same exact pin the `DearImGui` module introduced, this module being
  its third declarer after `VideoPlayer.ImGui`)
- License: MIT (first-party code)

Contains the source `Animation retargeting.ImGui` folder (12 `.cs` files at the pinned
revision; 11 land): `ConfidenceColors`, `CurvesTabBookkeeping`, `CurvesTabDraw`,
`CurvesTabState`, `EWorkbenchTab`, `IWorkbenchCommands`, `MappingTableDraw`,
`PassListBookkeeping`, `ValidationSummary`, `WorkbenchDraw`, and `WorkbenchState`. The
source's empty internal scaffold marker (`AnimationRetargetingImGui.cs`) is
dropped — it carries zero public API and nothing references it (see the dossier). It does
not contain the retargeting core or contracts (landed separately as
`HereticalSolutions.AnimationRetargeting` / `.Interfaces`), the Unity runtime/editor
bridges (a separate Unity package implements `IWorkbenchCommands` and hosts this content), the
source `.asmdef`, or `.meta` files.

The source family carries no generation suffix (folder `Animation retargeting.ImGui`,
namespace `HereticalSolutions.AnimationRetargeting.ImGui`); per D-015 no identifier or
namespace rename is required — the source identifiers land as-is.

## Example

```csharp
using HereticalSolutions.AnimationRetargeting.ImGui;

// The host mirrors its retarget session into WorkbenchState and implements
// IWorkbenchCommands (the Unity editor's command bridge does exactly this);
// the content renders the state and issues intents back through the seam.
var state = new WorkbenchState();
IWorkbenchCommands commands = myEditorBridge; // implements IWorkbenchCommands

var draw = new WorkbenchDraw();
draw.Draw(state, commands, renderModeWindow: true); // host calls this every frame
```

The host owns the ImGui context and the live frame; `WorkbenchDraw.Draw` renders the tab
bar, the active tab, and the status line (or wraps the content in its own window when
`renderModeWindow` is true). All list-mutation helpers on `WorkbenchState` keep the derived
source/target/active-track indices coherent — hosts go through them rather than mutating
the lists directly.

## Scope

This package is the ImGui integration of family inventory B.8: the engine-free workbench
content family over the landed retargeting core and contracts. It is the engine-free
prerequisite of the Unity editor package (the editor implements `IWorkbenchCommands`, hosts
`WorkbenchDraw`, and owns the scene bridge, baking, and GUI smoke). There is no DI binder
in the source family (binder-less). The package conveys no native binaries: `ImGui.NET`'s
bundled native `cimgui` payloads arrive only as the declared package's `runtimes` assets,
resolved by consumers from the feed (the DearImGui pattern).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/AnimationRetargeting.ImGui
```

Builds the package on `net10.0`, runs the re-hosted test suite (39 tests: the tab state
machine, confidence colors, pass-list bookkeeping, workbench-state mutation helpers,
curves-tab bookkeeping, validation summary, and the draw entry points' argument guards /
command-seam recording), inspects package/provenance, and verifies the import hashes
against the pinned source revision. The third-party closure (`ImGui.NET`) follows the
DearImGui/VideoPlayer.ImGui precedent: no automated consumer case; consumer verification
is deferred to the publication pipeline.

See the [module dossier](../../docs/migration/modules/animationretargeting-imgui.md).