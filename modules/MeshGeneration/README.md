# HereticalSolutions.MeshGeneration

Engine-independent mesh generation for the Heretical Framework: build, sweep,
extrude, lathe, and deform triangle meshes that travel as the `MeshData`
interchange currency — no engine types anywhere in the pipeline.

## Package

| Package ID | Contents |
|---|---|
| `HereticalSolutions.MeshGeneration` | The `MeshFactory` facade (`IMeshFactory`), the primitive generators (`PrimitiveGenerators`, `PrimitiveGenerators3D`, `PrimitiveGeneratorsExtended`), the profile generators (`ProfileGenerators`: extrude/lathe), the spline generators (`SplineSweepGenerator`, `RibbonGenerator`), the deformers (`LatticeDeformer` + `Lattice`, `SplinePathDeformer`), and the post-processing ops (`MeshDataOps`: normal/tangent recalculation, welding, winding flip, signed volume). |

The package targets `net10.0`, is MIT-licensed, and depends only on other
Heretical Framework packages and the BCL:
`HereticalSolutions.MeshGeneration.Interfaces` (the `MeshData` /
`MeshBuilder` / `EPrimitive` / `IMeshFactory` / `ILattice` / `IProfile2D`
contracts — landed by the parallel contracts change set),
`HereticalSolutions.Math` (`Bounds3`, `Color32`), and
`HereticalSolutions.Splines.Interfaces` (the `ISpline` / `SplineSample`
frame contracts the generators program against).

## Example

```csharp
using System.Numerics;

using HereticalSolutions.MeshGeneration;
using HereticalSolutions.Splines;

var factory = new MeshFactory();

// A primitive through the factory enum.
MeshData box = factory.Generate(EPrimitive.Box);

// Sweep a circular profile along a spline (parallel-transport frames,
// per-node scale channel, UVs around the outline and along the path).
ISpline path = /* any ISpline implementation */;
MeshData tube = SplineSweepGenerator.Sweep(path, new CircleProfile(0.5f, 16), rings: 32);

// Bend an existing mesh along a path, with optional twist.
MeshData bent = factory.DeformAlongSpline(
    PrimitiveGenerators.Box(new Vector3(0.5f, 4f, 0.5f)), path, axis: 1);

// Free-form deformation through a control-point lattice.
var lattice = new Lattice(4, 4, 4, box.Bounds);
lattice.SetHandleOffset(1, 1, 1, new Vector3(0.5f, 0f, 0f));
MeshData deformed = factory.DeformLattice(box, lattice);

// Post-processing: smooth normals, tangents, welding, winding.
MeshDataOps.RecalculateNormals(tube);
MeshDataOps.WeldVertices(tube, 1e-5f);
float volume = MeshDataOps.SignedVolume(tube); // positive = outward winding
```

## Behavior

- **One currency** — every generator and deformer produces or consumes
  `MeshData` (positions, normals, tangents, UVs, colors, triangle indices,
  submeshes); bounds are cached and invalidated by mutating ops.
- **Frames, not guesses** — sweeps and ribbons sample the path's
  parallel-transport frame (`Tangent`/`Normal`/`Binormal`) plus the per-node
  roll/scale channels; closed profiles get a seam vertex for UV continuity.
- **Caps are fans** — extrude/sweep caps triangulate as convex fans; the
  source's general triangulation route was never implemented upstream.
- **Deformation preserves topology** — lattice and path deformers clone
  indices/UVs/colors, recompute smooth normals, and leave outside-lattice
  vertices untouched unless global mode is requested.
- **Winding is verifiable** — `MeshDataOps.SignedVolume` returns the signed
  volume of a closed mesh (positive = outward/CCW winding).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/MeshGeneration
```

Builds the package, runs the module test suite (the 26 rehosted source NUnit
fixtures' tests across deformer, generator, and primitive suites), inspects
package/provenance, and compiles a consumer against the exact declared
closure.

See the [module dossier](../../docs/migration/modules/meshgeneration.md).