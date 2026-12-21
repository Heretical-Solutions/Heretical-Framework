# com.hereticalsolutions.splines.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework spline stack.

- Ported from `Assets/Scripts/Framework/Splines.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (all 3 sources byte-identical).
- Runtime assembly: `Heretical.Splines.Unity.CoreCLR`; editor assembly:
  `Heretical.Splines.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Splines.Unity/src/com.hereticalsolutions.splines.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.splines.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Splines.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Splines` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.Math` `0.1.0-alpha.1`)

and installs the UPM runtime adapter

- `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` — the Unity ↔
  `System.Numerics` conversion extensions (`ToNumerics`/`ToUnity`) the serialized-node
  conversions use. This package declares it in its `dependencies`; UPM resolves version
  dependencies only from a UPM registry or an embedded package, so the consumer supplies it by
  Git URL or embeds it alongside this package.

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine`/`UnityEditor` are provided by the editor and need no reference.

## Contents

- `Runtime/`: `SplineComponent` (the serializable 3D spline MonoBehaviour: node list with
  tangent modes, roll, and scale; runtime spline creation/invalidation; world-space position
  and sample helpers; gizmo drawing; `SplineChanged` event) and `SplineNodeData` (the
  Unity-serializable node carrier over the engine-independent `SplineNode`), plus
  `Spline2DComponent` (the plane-constrained 2D spline wrapper, XY or XZ, backed by the shared
  3D core).
- `Editor/`: `SplineComponentEditor` (scene-view editor: node position handles, tangent handles
  honoring modes, roll disc, insert on segment click, Ctrl+Click to append, Delete to remove,
  full Undo support).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.