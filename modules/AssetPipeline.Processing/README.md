# HereticalSolutions.AssetPipeline.Processing

**Status:** migrated (implemented-awaiting-review)

The processing layer for the HereticalSolutions Asset Pipeline: the versioned typed DTO
schemas (mesh/material/texture/animation/skeleton/scene/manifest-fragment) with their
deterministic binary serializer, the byte-oriented importer registry with the built-in
PPM/Raw/Text importers and the documented Assimp seam, the recipe engine (DAG graph with
registration- and audit-time validation, topological executor with failure isolation,
content-addressed derived cache), the standard per-source pipelines, and the deterministic
sub-asset guid derivation.

Lineage: imported from the `AssetPipelineV3.Processing` folder of the Unity source repository
at the exact pinned revision
`e095e8099479b0028f83e968934f43380af4cd0d` (`develop`, audited 2026-12-17).
The folder's 44 `.cs` files are imported under D-015 generation-suffix stripping; the
`.asmdef`/`.meta` sidecars are excluded (the product projects replace them). The
prerequisite `AssetPipeline.Interfaces` and `AssetPipeline.Archives` modules landed first
and are consumed by project reference. Full audit:
`docs/migration/modules/assetpipeline-processing.md`.

## What this package contains

- **Package:** `HereticalSolutions.AssetPipeline.Processing` **0.1.0-alpha.1**, `net10.0`
  (D-103: net10.0 only), C# 9 pinned by the root `Directory.Build.props`. BCL plus the
  landed `HereticalSolutions.AssetPipeline.Interfaces` and
  `HereticalSolutions.AssetPipeline.Archives` project references. No direct third-party
  dependency: no notices or ledger changes. The `Archives` dependency transitively carries
  its own pinned `K4os.Compression.LZ4` package dependency; the full consumer closure is
  recorded in the dossier.
- **Source:** 44 files in `src/HereticalSolutions.AssetPipeline.Processing/` — source
  subfolders preserved: the module root (`DtoPayloadDeserializer.cs`, `SubAssetGuid.cs`),
  `Cache/` (3), `DTOs/` (10), `Importers/` (12), `Recipes/` (17).
- **Tests:** `tests/HereticalSolutions.AssetPipeline.Processing.Tests/` — 49 NUnit tests
  re-hosted from the six Processing-exclusive fixtures of the pinned family test folder,
  plus 24 authored tests covering the seams the source fixtures do not reach (the typed-DTO
  payload deserializer seam, the standard pipeline builder, cache maintenance, the texture
  codec seam, and the recipe validation guards). The six cross-family fixtures of the
  family test folder stay with their sibling modules (see the dossier).

## D-015 naming

The module landed as **`modules/AssetPipeline.Processing`** with package
**`HereticalSolutions.AssetPipeline.Processing`** and namespace
**`HereticalSolutions.AssetPipeline.Processing`** — D-015 strips the generation segment
(`.V3`) from every product-owned name. Resolution safety: the source files reference the
family contracts by bare or relative names resolved by the C# enclosing-namespace walk —
`IPayloadDeserializer` resolves up to the landed contracts namespace
`HereticalSolutions.AssetPipeline`, and the source's `Archives.XxHash64` references resolve
up to the landed `HereticalSolutions.AssetPipeline.Archives` namespace — so every reference
resolves with no `using` additions and no aliases.

## Relationship to the landed AssetPipeline modules

- Consumes `HereticalSolutions.AssetPipeline.Interfaces` 0.1.0-alpha.1 by project
  reference: `IPayloadDeserializer` — the typed-DTO payload deserialization seam;
  `DtoPayloadDeserializer` is this module's implementation of it (the module's only
  contracts-package dependency).
- Consumes `HereticalSolutions.AssetPipeline.Archives` 0.1.0-alpha.1 by project reference:
  `XxHash64` — the streaming hash behind the derived-cache keys, the derived-cache entry
  checksums, and the recipe-set content hash.
- The source `AssetPipelineV3.Processing` assembly definition also grouped
  `AssetPipelineV3.Tracking` — a compile grouping only: the module's code has no
  `Tracking` dependency (the same finding as the landed `AssetPipeline.Tracking` dossier).
- Sibling families (`AssetPipelineV3.Baking`, `.Remote`, `.Unity`, `.Unity.Editor`,
  `.Tests`, `.Tests.PlayMode`) are not part of this module.

## Tests

- 49 re-hosted tests (names and assertions preserved, D-049 doc detokenization applied to
  fixture summaries/comments; two test names carrying source-generation/spec vocabulary
  were renamed — recorded in the dossier) from `DerivedCacheTests`,
  `DtoSerializationTests`, `ImporterRegistryTests`, `RecipeDeterminismHarnessTests`,
  `RecipeEngineTests`, `SubAssetGuidTests`, plus the trimmed `ArchiveTestHelpers`
  (deterministic-input members only, implementations unchanged).
- 24 authored tests in `DtoPayloadDeserializerTests`, `StandardPipelinesTests`,
  `DerivedCacheStoreMaintenanceTests`, `TextureCodecSeamTests`,
  `DescriptorEmitGuardTests`, `VariantEmitGuardTests`.
- The family test folder's six cross-family fixtures (`BuildDeduplicationAuditTests`,
  `BuildExclusionStashTests`, `EditorSettingsPersistenceTests`, `EndToEndBakeTests`,
  `ManifestDriftAuditorTests`, `UntrackedContentAuditorTests` — 50 tests, Unity.Editor /
  Baking scope) are excluded with recorded reasons; the 2 `Tests.PlayMode` tests need Unity
  (no Unity payload).

## Provenance

Source: Unity repository `Heretical Solutions/Heretical Unity Projects`, branch
`develop`, commit `e095e8099479b0028f83e968934f43380af4cd0d`, folder
`Assets/Scripts/Framework/AssetPipelineV3.Processing` (+ the six Processing fixtures of
`Assets/Scripts/Framework/AssetPipelineV3.Tests`). Per-file source and target hashes:
`migration.json`.