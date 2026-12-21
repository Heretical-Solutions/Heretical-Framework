# HereticalSolutions.BlockoutBrush.IO

Engine-independent blockout brush document IO for the Heretical Framework: the native
`.bmap` document format, Valve 220 `.map` export plus Valve 220 / Standard `.map` import,
OBJ export over the `MeshGeneration.IO` fallback writer, and the extensible
exporter/importer plugin registry over the BlockoutBrush document model.

## Package

- Package ID: `HereticalSolutions.BlockoutBrush.IO`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.BlockoutBrush` (the brush document model,
  IO contracts, and mesh emitter), `HereticalSolutions.BlockoutBrush.Interfaces`
  (`BrushFace`/`BrushPlane`/`UvAxes`), `HereticalSolutions.MeshGeneration.Interfaces`
  (`MeshBuilder`/`MeshData`), and `HereticalSolutions.MeshGeneration.IO`
  (`FallbackMeshWriters`) — all first-party, coordinated version
- License: MIT (first-party code)

Contains the source `BlockoutBrush.IO` folder (5 `.cs` files at the pinned revision):

- `Native/BmapFormat.cs` — the native `.bmap` format: stable key-order line-oriented
  text (diff-friendly), group/brush/leak-origin records, `G9` invariant-culture float
  round-trip, group-nesting and node-count DoS guards, plus the `BmapExporter`/
  `BmapImporter` plugin pair
- `Map/ValveMapFormat.cs` — Valve 220 `.map` export (CCW-from-outside face triples,
  TrenchBroom-compatible) and Valve 220 / Standard `.map` import (Standard imports
  approximate UVs by dominant-axis projection — a documented lossy path), plus the
  `Valve220Exporter`/`MapImporter` plugin pair
- `Obj/ObjExporter.cs` — OBJ export via `MeshGeneration.IO`'s fallback writer (no
  native dependency), adapted to the Stream-based plugin seam
- `ExporterRegistry.cs` — the extensible exporter/importer plugin registry
- `Formatting.cs` — the shared invariant-culture `G9` float format/parse used by the
  `.bmap`/`.map` writers and readers

It does not contain the `BlockoutBrush.IO.glTF` layer, the `.Unity`/`.Unity.Editor`
adapters, `.meta` sidecars, or the source asmdef.

The source namespace `HereticalSolutions.BlockoutBrush.IO` carried no generation suffix
and lands unchanged (original identifiers remain only in `sourcePath`/provenance — see
the dossier).

## Example

```csharp
using System.IO;
using System.Numerics;
using HereticalSolutions.BlockoutBrush;
using HereticalSolutions.BlockoutBrush.IO;

var document = new BrushDocument();
document.Root.Children.Add(new BrushNode
{
    Name = "Wall",
    Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2f, 2f, 2f)),
    Parent = document.Root,
});

// Native .bmap round-trip through the plugin seam.
var registry = new ExporterRegistry();
registry.Register(new BmapExporter());
registry.Register(new BmapImporter());

var stream = new MemoryStream();
registry.FindExporter(".bmap").Export(document, stream);
stream.Position = 0;
BrushDocument loaded = registry.FindImporter(".bmap").Import(stream);

// Valve 220 .map export (opens in TrenchBroom) and OBJ export.
registry.Register(new Valve220Exporter());
registry.Register(new ObjExporter());
```

## Scope

This package is the BlockoutBrush IO layer. The brush document model and the
`IDocumentExporter`/`IDocumentImporter` contracts land in `HereticalSolutions.BlockoutBrush`
(a prerequisite); the `.IO.glTF` layer and the `.Unity`/`.Unity.Editor` adapters are
separate later candidates. There is no DI binder in the source family (D-017
binder-less; hosts construct the registry/exporters directly).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/BlockoutBrush.IO
```

Builds the package on `net10.0`, runs the re-hosted source tests (the four
`.bmap`/Valve-220 round-trip and convention fixtures deferred from the BlockoutBrush
core landing), inspects package/provenance, and verifies the import hashes against the
pinned source revision. No automated consumer case: the closure includes third-party
packages (`Silk.NET.Assimp` via `HereticalSolutions.MeshGeneration.IO`, `ManifoldNET`
via `HereticalSolutions.BlockoutBrush`), which the first-party-only verification feed
cannot resolve (the MeshGeneration.IO / BlockoutBrush core / DearImGui precedent); the
exact closure is recorded in the module dossier.

See the [module dossier](../../docs/migration/modules/blockoutbrush-io.md).