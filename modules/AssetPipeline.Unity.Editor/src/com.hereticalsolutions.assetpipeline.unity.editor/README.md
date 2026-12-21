# com.hereticalsolutions.assetpipeline.unity.editor

Unity 7 CoreCLR editor tooling for the Heretical Framework asset pipeline.

- Ported from `Assets/Scripts/Framework/AssetPipelineV3.Unity.Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (all 21 sources carry the documented
  D-015 namespace strip, the `AssetPipelineV3Settings`/`...SettingsProvider` type
  renames, and the generation-token cleanup; recorded with per-file hashes in
  `migration.json`), plus the five Unity-editor EditMode fixtures from the family's
  `AssetPipelineV3.Tests/` folder.
- Editor assembly: `Heretical.AssetPipeline.Unity.Editor.CoreCLR`; EditMode test
  assembly: `Heretical.AssetPipeline.Unity.Editor.CoreCLR.Tests`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/AssetPipeline.Unity.Editor/src/com.hereticalsolutions.assetpipeline.unity.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile),
  Editor-platform-only assembly. The legacy Mono/netstandard profile, when authored,
  ships separately as `com.hereticalsolutions.assetpipeline.unity.editor` and must
  not be installed together with this one.

## Dependencies (Option C)

This package declares **no UPM or NuGet-backed dependencies**: a UPM package cannot
resolve its own dependencies, and the editor body references no type from the
runtime adapter (declare-what-you-use). The consuming project installs the framework
NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.AssetPipeline.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Archives` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Tracking` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Processing` `0.1.0-alpha.1`
- `HereticalSolutions.AssetPipeline.Baking` `0.1.0-alpha.1`

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`;
they resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEditor` is provided by the editor and needs no reference.

## Contents

- `Editor/Core/`: `EditorPipelineHost` (the editor session over the pipeline POCO
  APIs: tracker root discovery, importer registry, standard recipe set, derived
  cache), `AssetPipelineSettings` (+ the `ProjectSettings/AssetPipelineSettings.json`
  persistence), `BuildDeduplicationAudit`/`BuildExclusionStash`/
  `BuildDeduplicationReport` (the Q7 opt-in build deduplication),
  `ManifestDriftAuditor`/`ManifestDriftReport`, `UntrackedContentAuditor`/
  `UntrackedContentReport`, `UnityBuildInclusion`, `TrackedFileEnumerator`,
  `TrackerRootDiscovery`, `EditorJson`.
- `Editor/Windows/`: `AssetPipelineMenuItems` (the `Heretical/Asset Pipeline/...`
  menu tree), `AssetPipelineSettingsProvider` (the Project Settings page),
  `AssetPipelineBakeWindow`, `AssetTrackerWindow`, `ArchiveBrowserWindow`,
  `AssetPipelineAuditWindow`, `BuildDeduplicationBuildHook`, `EditorAuditRunner`.
- `Tests/EditMode/`: the five pure-EditMode fixtures (settings persistence + Q7
  default-false invariant, build-deduplication audit, exclusion stash, manifest
  drift, untracked content).

## Tests

The EditMode fixtures compile and run only when the consuming project lists the
package under `"testables"` in `Packages/manifest.json`
(`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.