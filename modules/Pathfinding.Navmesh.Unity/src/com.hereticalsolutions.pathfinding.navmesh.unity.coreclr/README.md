# com.hereticalsolutions.pathfinding.navmesh.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework pathfinding-over-navmesh stack.

- Ported from `Assets/Scripts/Framework/PathfindingV2.Navmesh.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 `Pathfinding.V2.Navmesh`/`Navmesh.V2.Unity` namespace strips, the numerics
  boundary adaptation onto `System.Numerics.Vector3` (which removes the package's last
  Silk.NET.Maths usage), and the consumer-facing doc rewrites recorded in the module's
  `migration.json`).
- Runtime assembly: `Heretical.Pathfinding.Navmesh.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/PathfindingV2.Navmesh.Unity/src/com.hereticalsolutions.pathfinding.navmesh.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.pathfinding.navmesh.unity` and must not be installed together with
  this one.

## Dependencies (Option C)

A UPM package cannot resolve its own dependencies. The consuming project installs the
framework NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.Navmesh` `0.1.0-alpha.1`
- `HereticalSolutions.Pathfinding.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

and two UPM co-install dependencies:

- `com.hereticalsolutions.navmesh.unity.coreclr` `0.1.0-alpha.1` (the `NavmeshSurface`
  bake/query layer this agent layer queries)
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` (the
  `LoggerFactoryUnity.BuildDefaultUnityLogger` factory used by `PathfindingAgent`)

This adapter needs **no** Silk.NET.Maths install: the numerics boundary adaptation moved every
core-boundary construction onto `System.Numerics.Vector3` (the landed core's boundary type),
and no body uses Silk afterwards (declare-what-you-use, D-005).

The asmdef references the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference. No vendored DLLs
(owner rule 2026-12-12, D-105).

## Contents

- `Runtime/`: the `NavmeshPathProvider` plain-C# path provider, the `PathfindingAgent`
  scene-facing MonoBehaviour, and the `AgentLocomotion` movement parameters.
