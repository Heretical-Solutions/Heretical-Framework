# HereticalSolutions.BlockoutBrush.Interfaces

Engine-independent contracts for the Heretical Framework BlockoutBrush level-editing family: the
undoable document-command seam, the convex-brush geometry carriers (plane, face, wound polygon,
per-face UV axes), the material-catalog plugin seam, and the validation issue records — the
contract surface the BlockoutBrush core, the IO layers, and the Unity/editor adapters bind to.

## Package

- Package ID: `HereticalSolutions.BlockoutBrush.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only (`System`, `System.Collections.Generic`,
  `System.Numerics` for `Vector2`/`Vector3`/`Vector4`)
- License: MIT (first-party code)

Contains the source `BlockoutBrush.Interfaces` folder (8 `.cs` files at the pinned revision):
`Commands/` (`IDocumentCommand`), `Geometry/` (`BrushPlane`, `BrushFace`, `FacePolygon`,
`UvAxes`, `EKeepSide`), `Materials/` (`IMaterialCatalog`, `MaterialInfo`), and `Validation/`
(`BrushIssue`, `EIssueSeverity`). It does not contain the BlockoutBrush core (ManifoldNET
dependency, a separate module), the `.IO`/`.IO.glTF` layers, the core `.Tests` folder, the
`.Unity`/`.Unity.Editor` adapters, `.meta` sidecars, or the source asmdef.

The source namespace `HereticalSolutions.BlockoutBrush` carried no generation suffix and lands
unchanged (original identifiers remain only in `sourcePath`/provenance — see the dossier).

## Example

```csharp
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.BlockoutBrush;

// A convex brush face is an outward-facing plane: Normal . X = Distance.
BrushPlane plane = BrushPlane.FromPoints(
    new Vector3(0f, 0f, 0f),
    new Vector3(1f, 0f, 0f),
    new Vector3(0f, 0f, 1f));

BrushFace face = new BrushFace(plane, "textures/block", UvAxes.Default);

FacePolygon polygon = new FacePolygon(face, new List<Vector3>
{
    new Vector3(0f, 0f, 0f),
    new Vector3(1f, 0f, 0f),
    new Vector3(0f, 0f, 1f),
});
```

## Scope

This package is the contracts boundary of the BlockoutBrush family: the source interfaces folder
is imported as its own top-level module, and the core (`HereticalSolutions.BlockoutBrush`), the
`.IO`/`.IO.glTF` layers, and the `.Unity`/`.Unity.Editor` adapters reference it once they land.
The package is contract-only — no concrete implementation of any contract lives here (pinned by
the authored contract-shape tests). There is no DI binder in the source family (D-017
binder-less; the interfaces folder has no composition surface).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/BlockoutBrush.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (16 tests: plane-math
behavior, UV defaults, carrier behavior, enum surfaces, plus reflection contract-shape pins),
inspects package/provenance, verifies the import hashes against the pinned source revision, and
runs the clean-consumer case (the package closure is first-party-free: exactly this package).

See the [module dossier](../../docs/migration/modules/blockoutbrush-interfaces.md).