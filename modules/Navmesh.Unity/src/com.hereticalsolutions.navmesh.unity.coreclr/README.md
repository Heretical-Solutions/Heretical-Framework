# com.hereticalsolutions.navmesh.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework navmesh stack.

- Ported from `Assets/Scripts/Framework/NavmeshV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 `Navmesh.V2`/`Pathfinding.V2.Navmesh` namespace strips, the numerics
  boundary adaptation onto `System.Numerics.Vector3`, the rewritten `AssemblyInfo.cs`
  internals seam, and the consumer-facing doc rewrites recorded in the module's
  `migration.json`).
- Runtime assembly: `Heretical.Navmesh.Unity.CoreCLR`; editor assembly:
  `Heretical.Navmesh.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Navmesh.Unity/src/com.hereticalsolutions.navmesh.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.navmesh.unity` and must not be installed together with this one.

## Dependencies (Option C)

A UPM package cannot resolve its own dependencies. The consuming project installs the
framework NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Navmesh` `0.1.0-alpha.1`
- `HereticalSolutions.Pathfinding.Navmesh.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

and one UPM co-install dependency:

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` (the
  `LoggerFactoryUnity.BuildDefaultUnityLogger` factory used by `NavmeshSurface`)

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference. No vendored DLLs
(owner rule 2026-12-12, D-105). This adapter needs **no** `Silk.NET.Maths` install: the
vestigial `SilkConversions` converter — the package's only Silk.NET.Maths user — was removed
as dead code on 2026-12-20 (owner-approved; the `deadCodeRemoval` record in the module's
`migration.json`).

## Contents

- `Runtime/`: the `NavmeshSurface` baked-navmesh component, the `NavmeshBaker` bake
  orchestration, the `NavmeshAsset` persisted Detour tile-data asset, the
  `NavmeshSettingsSurrogate` bake-settings POCO bridge, `NavmeshOffMeshLink`,
  `NavmeshAreaSource`, `NavmeshSpace`/`NavmeshGeometrySourceMode` enums,
  `PrimitiveMeshes` (collider-sourced geometry), and the `AssemblyInfo` internals seam.
- `Editor/`: the `NavmeshSurfaceEditor` inspector (bake/clear/persist) and the
  `NavmeshPathTestTool` scene-view path testing tool.
