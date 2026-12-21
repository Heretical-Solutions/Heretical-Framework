# HereticalSolutions.BlockoutBrush

Engine-independent blockout brush level-editing core for the Heretical Framework: the
plane-defined convex brush kernel, the brush document graph with undo/redo commands,
pluggable CSG backends, grid snapping, mesh emission with Valve-220 UV evaluation,
document validation with voxel leak detection, rotating document backups, and camera
bookmarks — the implementation surface the `.IO` layers and the Unity/editor adapters
bind to.

## Package

- Package ID: `HereticalSolutions.BlockoutBrush`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.BlockoutBrush.Interfaces`,
  `HereticalSolutions.Math`, and `HereticalSolutions.MeshGeneration.Interfaces`
  (first-party contracts/core, coordinated version) and `ManifoldNET` `[1.0.7-alpha]`
  (third-party, Apache-2.0; the C# P/Invoke binding for the Manifold geometry library,
  consumed only by the opt-in native CSG backend)
- License: MIT (first-party code); the third-party ManifoldNET binding and its native
  library remain under Apache-2.0, recorded in the product notices

Contains the source `BlockoutBrush` folder (26 `.cs` files at the pinned revision):
the geometry kernel (`Brush`, `BrushFactory`, `BrushOps`, `Clipper`, `ConvexityValidator`,
`WindingSolver`/`WindingCache`, `BrushEpsilon`), the document graph (`BrushDocument`,
`DocumentNode`/`BrushNode`/`GroupNode`/`LeakOriginNode`/`EntityNode`), the command stack
and the document commands, the CSG backends (`ICsgBackend`, `BspCsgBackend` default,
`ManifoldCsgBackend` opt-in native-backed, `CsgBackendSelector`), the grid (`GridSettings`,
`Snapper`), the meshing (`BrushMeshEmitter`, `FaceUvSolver`), the core-owned IO contracts
and backup rotation (`IDocumentExporter`/`IDocumentImporter`, `DocumentBackups`), the
validation (`DocumentValidator`, `LeakDetector`, `Measurement`), and `CameraBookmark`.
It does not contain the `BlockoutBrush.Interfaces` contracts (a separate module), the
`.IO`/`.IO.glTF` layers, the `.Unity`/`.Unity.Editor` adapters, `.meta` sidecars, or
the source asmdef.

The source namespace `HereticalSolutions.BlockoutBrush` carried no generation suffix and
lands unchanged (original identifiers remain only in `sourcePath`/provenance — see the
dossier).

**Native note (linux-x64 tracked — resolved 2026-12-18).** The `ManifoldNET` package ships
**win-x64-only** native binaries (`manifoldc.dll` + `tbb12.dll`); there is no linux-x64/macOS
native on the feed. The batch-9 landing recorded the gap as a deferred platform fix; batch 10
(owner-approved 2026-12-18, "do it, will fix it once it's migrated") closed it with the tracked
native `lib/manifold/2.5.1/runtimes/linux-x64/native/libmanifoldc.so` and its AGENTS.md §6.4
provenance manifest `lib/manifold/2.5.1/manifest.json`. The binding's `DllImport("manifoldc")`
maps directly to `libmanifoldc.so` — no resolver needed; linux-x64 consumers deploy the file
next to their application or on the loader search path, and this module's test project copies
it next to the test assemblies so all 43 tests (including the 5 cross-backend Manifold tests)
run on linux-x64. The native is not carried in the package payload. The Manifold backend still
probes its native lazily (`ManifoldCsgBackend.IsAvailable`) and reports unavailable rather than
failing when no native is loadable, so every non-Manifold surface (BSP backend, kernel,
document, commands, grid, meshing, validation, backups) stays fully usable without any native.
macOS and other platform natives remain future candidates. See the module dossier (§12) and the
third-party ledger for the full record.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.BlockoutBrush;

// A convex brush from factory primitives; validity is validator-enforced.
Brush box = BrushFactory.Box(Vector3.Zero, new Vector3(2f, 2f, 2f));

// CSG through the default BSP backend (no native required).
var backend = new CsgBackendSelector(new ICsgBackend[] { new BspCsgBackend() });
ICsgBackend csg = backend.Resolve(ECsgBackendId.Bsp);
IReadOnlyList<Brush> pieces =
    csg.Execute(ECsgOperation.Subtract, box, BrushFactory.Box(new Vector3(1f, 0f, 0f), Vector3.One));

// Undo/redo through the document command stack.
var document = new BrushDocument();
var stack = new CommandStack();
var node = new BrushNode { Name = "Box", Brush = box, Parent = document.Root };
stack.Push(new AddNodeCommand(document.Root, node));
stack.Undo();
stack.Redo();
```

## Scope

This package is the BlockoutBrush core. The contracts land separately in
`HereticalSolutions.BlockoutBrush.Interfaces` (a prerequisite); the `.IO` layer
(Bmap/Valve220/Obj import/export) and the `.Unity`/`.Unity.Editor` adapters are separate
later candidates. There is no DI binder in the source family (D-017 binder-less; the core
has no composition surface — hosts construct the selector/backends directly).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/BlockoutBrush
```

Builds the package on `net10.0`, runs the re-hosted source tests (43 tests; the test
project copies the tracked linux-x64 Manifold native next to the test assemblies, so all 43 —
including the 5 cross-backend Manifold tests — run and pass on linux-x64: 43/43, 0 skipped;
on a host without a loadable native those 5 skip via the availability probe), inspects
package/provenance, and verifies the import hashes against the pinned source revision. No automated consumer case:
the package depends on the third-party `ManifoldNET` package, which the first-party-only
verification feed cannot resolve (the Navmesh/DotRecast precedent); the exact closure is
recorded in the module dossier.

See the [module dossier](../../docs/migration/modules/blockoutbrush-core.md).