# com.hereticalsolutions.volumes.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework volume stack.

- Ported from the source `Volumes.Unity` folder at the pinned revision
  (provenance in the module's `migration.json`); the engine-independent
  `Volumes` / `Volumes.Interfaces` core landed earlier as `modules/Volumes`
  and `modules/Volumes.Interfaces`.
- Runtime assembly: `Heretical.Volumes.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Volumes.Unity/src/com.hereticalsolutions.volumes.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.volumes.unity` and must not be installed together
  with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve
its own dependencies. The consuming project installs the framework NuGet
packages at the project level first, then this adapter. The direct set (the
three DLLs the asmdefs reference):

- `HereticalSolutions.Volumes.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Volumes` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`

and their first-party transitive closure (resolved automatically by NuGet):

- `HereticalSolutions.SpacePartitioning` `0.1.0-alpha.1`

`HereticalSolutions.Volumes` pulls `HereticalSolutions.SpacePartitioning` in
transitively (its spatial registry index); the adapter itself consumes only
the three interfaces/implementation DLLs above, so the SpacePartitioning
implementation is not an asmdef reference.

The `Runtime` and `Tests/EditMode` asmdefs reference the framework DLLs by bare
name through `precompiledReferences`; they resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py` in the consuming project,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by
the editor and needs no reference.

## Contents

- `Runtime/`:
  - `Conversions.cs` — `VolumeConversions`: engine-agnostic <-> UnityEngine
    value conversions (vectors, quaternions, bounds/AABB3), as extension
    methods on both sides.
  - `VolumeInstanceBehaviour.cs` — `VolumeInstanceBehaviour` (and its
    `EShapeKind`): scene placement/preview for volume instances. Builds a
    `VolumeInstance` (sphere/box/OBB/capsule/cylinder/plane shapes from
    serialized local-space parameters), registers it with the injected
    `IVolumeRegistry` on enable and unregisters on disable, pushes the
    transform into the instance (near-uniform scale = largest lossy-scale
    component), and re-indexes the registry on sync/rebuild while preserving
    the payload and priority.
  - `Gizmos/VolumeDebugDraw.cs` — `VolumeDebugDraw`: gizmo drawing for
    shapes (local space, scaled by the instance's transform), world AABBs,
    and the capsule/cylinder/plane/circle primitives, with degenerate-case
    early-outs (zero-length axes, zero plane normal).
- `Tests/EditMode/`: conversion round-trip proofs, gizmo dispatch/state-
  restoration/degenerate-case proofs, and behaviour lifecycle proofs (shape
  construction per kind, registry register/unregister on enable/disable,
  transform sync, payload/priority forwarding, registry swap) over a
  recording registry double.

## Scope boundaries

This adapter is the Unity host surface for the volume stack: scene placement,
registry registration, gizmos, and value conversions. It adds no spatial
indexing, no serialization, and no rendering of its own — queries and index
backends belong to the engine-independent `HereticalSolutions.Volumes` /
`HereticalSolutions.SpacePartitioning` packages, and gizmo drawing is
editor/scene-view presentation only.

## Tests

EditMode tests compile only when the consuming project lists the package under
`"testables"` in `Packages/manifest.json`
(`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.