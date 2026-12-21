# com.hereticalsolutions.worldstreaming.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework world streaming stack.

- Ported from `Assets/Scripts/Framework/WorldStreaming.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 `SpacePartitioningV2`/`AssetPipelineV3` namespace strips and the
  consumer-facing doc rewrites recorded in the module's `migration.json`).
- Runtime assembly: `Heretical.WorldStreaming.Unity.CoreCLR`; sample assembly
  `Heretical.WorldStreaming.Unity.CoreCLR.Samples.Monorail` (true opt-in sample under the
  hidden `Samples~` folder, below).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/WorldStreaming.Unity/src/com.hereticalsolutions.worldstreaming.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.worldstreaming.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project
level first, then this adapter:

- `HereticalSolutions.WorldStreaming.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.WorldStreaming` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1` (camera-anchor frustum-view seam)
- `HereticalSolutions.Volumes` `0.1.0-alpha.1` (composite interest-volume operation; also a
  transitive dependency of `HereticalSolutions.WorldStreaming`)

The camera streaming anchor also consumes the `com.hereticalsolutions.frustum.unity.coreclr`
UPM adapter (`CameraFrustumView`): install that adapter alongside this one (Git URL, same
project). The runtime asmdef references its assembly `Heretical.Frustum.Unity.CoreCLR` by
name — an asmdef reference, not a package dependency — so it resolves when both adapters are
installed in the project.

The `Runtime` and `Tests/EditMode` asmdefs reference the framework DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md`
section 9). `UnityEngine` is provided by the editor and needs no reference.

## Contents

- `Runtime/`: the `WorldStreamerBehaviour` host driver (configure/attach/pass over the
  scheduler), `WorldStreamerSettings` (serialized budgets/policies), the `CameraStreamingAnchor`
  (camera-backed streaming anchor: frustum ∪ near-radius sphere interest volume) and the
  `StreamingDebugDraw` gizmo overlay (chunk grid, candidate set, anchor volumes/frusta), the
  `AssetRuntimeCellLoader` (the primary asset-runtime content backend), the `DirectPrefabCellLoader`
  and `ResourcesCellLoader` content backends, the `GameObjectInstanceAdapter`/`GameObjectInstancePool`,
  `CompositeInstanceAdapter`, `AdditiveSceneActivationAdapter`, `LodGroupHlodAdapter`,
  `StreamingPrefabRegistry`, `UnityStreamingContentExtensions`, `LoaderNormalizationReport`,
  `IUnityLoadedContent`, `WorldStreamingUnityConversions`, and the assembly marker.
- `Samples~/Monorail/`: the Monorail streaming sample rig (true opt-in sample — the `~`-suffixed
  folder is hidden from Unity's importer, so a Git-URL install neither imports nor compiles it;
  import via Package Manager ▸ this package ▸ Samples): a procedurally generated placeholder world
  streamed through the direct-prefab backend with an orbiting `CameraStreamingAnchor`
  (`MonorailStreamingBootstrap` + `MonorailSampleWorldGenerator` + `MonorailCameraMover`).
- `Tests/EditMode/`: settings round-trip/clamp/default tests plus the
  `AssetRuntimeCellLoader` handle-normalization/shared-acquire/rollback tests over a fake
  asset runtime.

The `WorldStreamerBehaviour` driver does not draw gizmos automatically; call
`StreamingDebugDraw.DrawStreamer(streamer, drawCandidates)` from your own `OnDrawGizmos`
to overlay a configured streamer (chunk grid, candidate set, and every registered
`CameraStreamingAnchor`'s volumes and frustum).

## Tests

EditMode tests compile only when the consuming project lists the package under `"testables"`
in `Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.
