# com.hereticalsolutions.assetpipeline.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework asset pipeline runtime.

- Ported from `Assets/Scripts/Framework/AssetPipelineV3.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (all 6 sources carry the documented
  D-015 namespace strip and generation-token cleanup; recorded with per-file hashes
  in `migration.json`), plus the sibling `AssetPipelineV3.Tests.PlayMode/` fixture.
- Runtime assembly: `Heretical.AssetPipeline.Unity.CoreCLR`; PlayMode test assembly:
  `Heretical.AssetPipeline.Unity.CoreCLR.Tests.PlayMode`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/AssetPipeline.Unity/src/com.hereticalsolutions.assetpipeline.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.assetpipeline.unity` and must not be installed together
  with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve
its own dependencies. The consuming project installs the framework NuGet packages at
the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.AssetPipeline.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Archives` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Runtime` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Processing` `0.1.0-alpha.1`

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`;
they resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference.

## Contents

- `Runtime/`: `AssetRuntimeHost` (the MonoBehaviour composition root: inspector
  archive mounting with priorities, per-frame async completion pump, scene/mesh/
  material/texture acquisition, OSLink content root), `GameObjectAssetRefTracker`
  (GameObject-lifetime lease tracking), and the four engine materializers
  (`MeshMaterializer`, `MaterialMaterializer`, `TextureMaterializer`,
  `SceneMaterializer`) over the baked DTOs.
- `Tests/PlayMode/`: `AssetRuntimeHostPlayModeTests` (3 fixtures: mount/acquire/
  materialize through the host, tracker release-on-destroy, async acquire completion
  on the main-thread pump).

## Tests

The PlayMode fixtures compile and run only when the consuming project lists the
package under `"testables"` in `Packages/manifest.json`
(`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.