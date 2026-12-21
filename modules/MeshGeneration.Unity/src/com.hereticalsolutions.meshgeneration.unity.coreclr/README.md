# com.hereticalsolutions.meshgeneration.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework mesh-generation stack.

- Ported from `Assets/Scripts/Framework/Mesh generation.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (all 10 sources byte-identical).
- Runtime assembly: `Heretical.MeshGeneration.Unity.CoreCLR`; editor assembly:
  `Heretical.MeshGeneration.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/MeshGeneration.Unity/src/com.hereticalsolutions.meshgeneration.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.meshgeneration.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.MeshGeneration.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.MeshGeneration` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.Math` `0.1.0-alpha.1`)
- `HereticalSolutions.Splines.Interfaces` `0.1.0-alpha.1` (the `ISpline` contract the
  spline-consuming components read through `SplineComponent.GetSpline()`)

and installs the UPM runtime adapters

- `com.hereticalsolutions.splines.unity.coreclr` `0.1.0-alpha.1` — `SplineComponent`, the
  serialized-spline MonoBehaviour the procedural components reference (and the base type the
  downstream BlockoutBrush consumer maps to). This package declares it in its `dependencies`;
  UPM resolves version dependencies only from a UPM registry or an embedded package, so the
  consumer supplies it by Git URL or embeds it alongside this package.
- `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` — the Unity ↔
  `System.Numerics` conversion extensions (`ToNumerics`/`ToUnity`) the lattice and converter
  bodies use. Also declared in `dependencies`, same supply rule.

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine`/`UnityEditor` are provided by the editor and need no reference.

## Contents

- `Runtime/`: `ProceduralMeshComponent` (the abstract base: regenerates on validate and on
  spline change, writes to the attached `MeshFilter`), `ProceduralPrimitiveComponent`
  (the 21 `EPrimitive` shapes via `MeshFactory`: boxes, spheres, cylinders, cones, capsules,
  tori, planes, grids, polyhedra, and more), `SplineSweepComponent` (sweeps a
  circular profile along a referenced spline), `RibbonComponent` (a flat ribbon along a
  referenced spline), `SplineDeformComponent` (bends/twists the attached mesh along a
  referenced spline), `LatticeComponent` (the FFD lattice: an N×N×N grid of control-point
  offsets with gizmo drawing) and `LatticeModifierComponent` (applies a lattice deformation
  to a source-mesh snapshot), plus `MeshDataConverter` (the engine-agnostic `MeshData` ↔
  `UnityEngine.Mesh` conversion).
- `Editor/`: `LatticeComponentEditor` (scene-view per-handle position editing with Undo) and
  `MeshBakingEditor` (GameObject creation menu entries plus "Save Mesh As Asset" for any
  procedural component's last generated mesh).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.