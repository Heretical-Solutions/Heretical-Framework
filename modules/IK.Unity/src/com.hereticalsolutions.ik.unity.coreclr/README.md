# com.hereticalsolutions.ik.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework inverse kinematics stack.

- Ported from `Assets/Scripts/Framework/IKV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 `IK.V2` -> `IK` namespace/menu strip, the `Synchronization.V2` ->
  `Synchronization` using/cref strip, and the consumer-facing doc rewrites recorded in the
  module's `migration.json`).
- Runtime assembly: `Heretical.IK.Unity.CoreCLR`; editor assembly:
  `Heretical.IK.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/IKV2.Unity/src/com.hereticalsolutions.ik.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.ik.unity` and must not be installed together with this one.

## Dependencies (Option C)

A UPM package cannot resolve its own dependencies. The consuming project installs the
framework NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.IK.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.IK` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`
- `HereticalSolutions.Synchronization.Interfaces` `0.1.0-alpha.1`

and one UPM co-install dependency:

- `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` (the
  `Heretical.Math.Unity.CoreCLR` conversions used by the chain/solver components)

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference. No vendored DLLs
(owner rule 2026-12-12, D-105).

## Contents

- `Runtime/`: the `AIKSolverComponent` base driver (chain state, goal source, drive modes,
  gizmos, synchronization tick), the `FabrikSolverComponent`, `CcdSolverComponent`,
  `DampedLeastSquaresSolverComponent`, `GradientDescentSolverComponent`, and
  `TwoBoneSolverComponent` solver components, the `IKChain2DComponent` planar solver, the
  `IKJointComponent` joint authoring component with constraint gizmos, and the `EIKDriveMode`
  enum. `TwoBoneSolverComponent` (added 2026-12-20) is authored against the engine-independent
  `TwoBoneSolver` — the source pin ships no TwoBone Unity component — and requires exactly two
  joints with an optional pole transform for bend-plane control.
- `Editor/`: the `TentacleMigration` legacy-playground migration tool and the
  `TentacleCcdDuplicates` CCD playground tool (Development scene 2).
