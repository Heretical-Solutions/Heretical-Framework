# HereticalSolutions.AssetPipeline.Baking

**Status:** migrated (implemented-awaiting-review)

The baking layer for the HereticalSolutions Asset Pipeline: the headless bake
entry point (tracked sources → import → recipes → derived cache → deterministic
asset-pipeline archive, with atomic temp-file + move emission and the
no-partial-archive failure promise), the deterministic archive manifest builder
(fragment merge with duplicate-path/guid, chainlink, and dependency-edge
validation before a single byte is written), the bake request/report records,
and the typed bake exceptions.

Lineage: imported from the `AssetPipelineV3.Baking` folder of the Unity source
repository at the exact pinned revision
`e095e8099479b0028f83e968934f43380af4cd0d` (`develop`, audited 2026-12-17).
The folder's 5 `.cs` files are imported under D-015 generation-suffix stripping;
the `.asmdef`/`.meta` sidecars are excluded (the product projects replace them).
The prerequisite `AssetPipeline.Interfaces`, `AssetPipeline.Archives`, and
`AssetPipeline.Processing` modules landed first and are consumed by project
reference (Processing arrived on the sibling branch this module rebases onto).
Full audit: `docs/migration/modules/assetpipeline-baking.md`.

## What this package contains

- **Package:** `HereticalSolutions.AssetPipeline.Baking` **0.1.0-alpha.1**, `net10.0`
  (D-103: net10.0 only), C# 9 pinned by the root `Directory.Build.props`. BCL
  plus the landed `HereticalSolutions.AssetPipeline.Interfaces`,
  `HereticalSolutions.AssetPipeline.Archives`, and
  `HereticalSolutions.AssetPipeline.Processing` project references. No direct
  third-party dependency: no notices or ledger changes. The `Archives`
  dependency transitively carries its own pinned `K4os.Compression.LZ4` package
  dependency; the full consumer closure is recorded in the dossier.
- **Source:** 5 files in `src/HereticalSolutions.AssetPipeline.Baking/`
  (flat source layout preserved: `AssetBake.cs`, `ArchiveManifestBuilder.cs`,
  `BakeExceptions.cs`, `BakeReport.cs`, `BakeRequest.cs`).
- **Tests:** `tests/HereticalSolutions.AssetPipeline.Baking.Tests/` — 14 NUnit
  tests re-hosted from the two Baking fixtures of the pinned family test folder
  (`ArchiveBuilderValidationTests`, `EndToEndBakeTests`), plus 10 authored tests
  covering the argument guards, source-reader failure recording, the
  previous-archive-untouched promise, the texture-compression hint path, and the
  orphan-entry warnings. The end-to-end fixture references the landed
  `AssetPipeline.Runtime` and `AssetPipeline.Tracking` modules (test-only
  references; the package itself has no Runtime/Tracking dependency).

## D-015 naming

The module landed as **`modules/AssetPipeline.Baking`** with package
**`HereticalSolutions.AssetPipeline.Baking`** and namespace
**`HereticalSolutions.AssetPipeline.Baking`** — D-015 strips the generation
segment (`.V3`) from every product-owned name. Resolution safety: the source
files reference the family contracts by bare or relative names resolved by the
C# enclosing-namespace walk — `ChainlinkRecord`/`ChainlinkVariant`/
`AssetLinkTags` resolve up to the landed contracts namespace
`HereticalSolutions.AssetPipeline`, and the source's `Archives`/`Processing`
references resolve up to the landed `HereticalSolutions.AssetPipeline.Archives`
/ `HereticalSolutions.AssetPipeline.Processing` namespaces — so every reference
resolves with no `using` additions and no aliases.

## Relationship to the landed AssetPipeline modules

- Consumes `HereticalSolutions.AssetPipeline.Interfaces` 0.1.0-alpha.1 by
  project reference: `ChainlinkRecord`, `ChainlinkVariant`, `AssetLinkTags`.
- Consumes `HereticalSolutions.AssetPipeline.Archives` 0.1.0-alpha.1 by project
  reference: `ArchiveWriter` (the deterministic bake-time archive writer).
- Consumes `HereticalSolutions.AssetPipeline.Processing` 0.1.0-alpha.1 by
  project reference: the importer registry, the recipe engine and standard
  pipelines, the derived cache, the manifest-fragment DTOs, and the deterministic
  sub-asset guid derivation — the bake's entire processing surface.
- The source `AssetPipelineV3.Baking` assembly definition also grouped
  `AssetPipelineV3.Runtime` and `AssetPipelineV3.Tracking` — compile groupings
  only: the module's code has no Runtime/Tracking dependency (the re-hosted
  end-to-end test consumes both, as a test-only reference).
- Sibling families (`AssetPipelineV3.Remote`, `.Unity`, `.Unity.Editor`,
  `.Tests`, `.Tests.PlayMode`) are not part of this module.

## Tests

- 14 re-hosted tests (names and assertions preserved; D-049 doc detokenization
  applied to fixture summaries/comments; the fixture helper references retargeted
  to the module's `BakeTestHelpers`) from `ArchiveBuilderValidationTests` (7) and
  `EndToEndBakeTests` (7).
- 10 authored tests in `AssetBakeGuardTests`: null/empty argument guards, the
  missing source-byte-reader guard, throwing/null reader recording with no
  archive written, the previous-archive-untouched + no-temp-files promise,
  `BakeAndThrow` success, the texture-compression hint path, and the
  orphan-entry warnings.
- The family test folder's `ManifestDriftAuditorTests` (Unity.Editor
  manifest-drift scope) and the remaining cross-family fixtures stay with their
  sibling modules (see the dossier).

## Provenance

Source: Unity repository `Heretical Solutions/Heretical Unity Projects`, branch
`develop`, commit `e095e8099479b0028f83e968934f43380af4cd0d`, folder
`Assets/Scripts/Framework/AssetPipelineV3.Baking` (+ the two Baking fixtures of
`Assets/Scripts/Framework/AssetPipelineV3.Tests`). Per-file source and target
hashes: `migration.json`.