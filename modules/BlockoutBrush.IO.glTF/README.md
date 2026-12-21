# HereticalSolutions.BlockoutBrush.IO.glTF

glTF binary (.glb) export for the Heretical Framework BlockoutBrush family: one mesh
per brush, one primitive per material group, a development-material fallback for
untagged faces, and a Y-up glTF 2.0 container over the BlockoutBrush document model.

## Package

- Package ID: `HereticalSolutions.BlockoutBrush.IO.glTF`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.BlockoutBrush` (the brush document
  model, the `IDocumentExporter` contract, and the winding cache),
  `HereticalSolutions.BlockoutBrush.Interfaces` (`BrushFace`/`BrushPlane`/`UvAxes`),
  `SharpGLTF.Core` `[1.0.7]` (the glTF 2.0 model and GLB writer), and
  `SharpGLTF.Toolkit` `[1.0.7]` (the mesh/material/scene authoring API) —
  first-party at the coordinated version, third-party exact-pinned (MIT;
  `SharpGLTF.Runtime` resolves transitively via the Toolkit package)
- License: MIT (first-party code)

Contains the source `BlockoutBrush.IO.glTF` folder (1 `.cs` file at the pinned
revision):

- `GlbExporter.cs` — the `IDocumentExporter` plugin (`Id` `"glb"`, extension
  `".glb"`): one mesh per brush node (named by the node), one primitive per
  material group over the wound face polygons, a `dev/grid_default` fallback for
  faces without a material, an export-wide material cache, and SharpGLTF's GLB
  2.0 writer. glTF is Y-up like the brush documents, so the exporter performs no
  axis flip.

The source family is export-only at the pinned revision (no glTF importer
exists); the asmdef and `.meta` sidecars are excluded. The source namespace
`HereticalSolutions.BlockoutBrush.IO` carried no generation suffix and lands
unchanged — the `.glTF` suffix belongs to the package/folder/assembly IDs only
(see the dossier).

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
    Brush = BrushFactory.Box(Vector3.Zero, new Vector3(2f, 2f, 2f), "walls/brick"),
    Parent = document.Root,
});

// Direct export through the document plugin contract...
var stream = new MemoryStream();
new GlbExporter().Export(document, stream);   // writes a GLB 2.0 container

// ...or through the landed exporter registry (HereticalSolutions.BlockoutBrush.IO).
var registry = new ExporterRegistry();
registry.Register(new GlbExporter());
registry.FindExporter(".glb").Export(document, stream);
```

## Scope

This package is the BlockoutBrush glTF export layer. The brush document model and
the `IDocumentExporter`/`IDocumentImporter` contracts land in
`HereticalSolutions.BlockoutBrush` (a prerequisite), and the extensible
`ExporterRegistry` lands in `HereticalSolutions.BlockoutBrush.IO` (the
registration seam — this package does not depend on it). The `.Unity`/`.Unity.Editor`
adapters are separate later candidates; this package is their prerequisite. There
is no DI binder in the source family (binder-less; hosts construct the exporters
directly).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/BlockoutBrush.IO.glTF
```

Builds the package on `net10.0`, runs the authored exporter fixtures (identity,
plugin-registry registration, and GLB container/JSON-chunk structure over real
exported bytes), inspects package/provenance, and verifies the import hash against
the pinned source revision. No automated consumer case: the closure includes
third-party packages (`SharpGLTF.*` and `ManifoldNET` via the BlockoutBrush core),
which the first-party-only verification feed cannot resolve (the
BlockoutBrush.IO / MeshGeneration.IO / DearImGui / VideoPlayer.ImGui precedent);
the exact closure is recorded in the module dossier.

See the [module dossier](../../docs/migration/modules/blockoutbrush-io-gltf.md).