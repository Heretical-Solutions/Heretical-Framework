# HereticalSolutions.AssetPipeline.Runtime

**Status:** migrated (implemented-awaiting-review)

The runtime asset manager for the HereticalSolutions Asset Pipeline: mount/unmount over
`IAssetArchive` with bake-time manifest validation re-asserted at mount, chainlink-aware
name resolution with variant merging across archives, refcounted `IAssetRef<T>` leases,
transitive dependency loading with visited-set semantics, the deserializer and materializer
seams, async acquire with posted-completion pumping and cancel-equals-release semantics,
host-registered in-memory instances (RTLink), and the dev/CI runtime integrity checker.

Lineage: imported from the `AssetPipelineV3.Runtime` folder of the Unity source repository
at the exact pinned revision
`e095e8099479b0028f83e968934f43380af4cd0d` (`feature/engine`, audited 2026-12-17).
The folder's 9 `.cs` files are imported under D-015 generation-suffix stripping; the
`.asmdef`/`.meta` sidecars are excluded (the product projects replace them). The
prerequisite `AssetPipeline.Interfaces` family landed first (branch
`feat/assetpipeline-v3-interfaces`, commits 8744cf1 + 2deb888) and is consumed by project
reference. Full audit: `docs/migration/modules/assetpipeline-v3-runtime.md`.

## What this package contains

- **Package:** `HereticalSolutions.AssetPipeline.Runtime` **0.1.0-alpha.1**, `net10.0`
  (D-103: net10.0 only), C# 9 pinned by the root `Directory.Build.props`. Pure BCL plus the
  landed `HereticalSolutions.AssetPipeline.Interfaces` project reference. No third-party
  dependency: no notices or ledger changes.
- **Source:** 9 files in `src/HereticalSolutions.AssetPipeline.Runtime/` —
  `AssetRuntime.cs`, `AssetRuntimeSettings.cs`, `AsyncAssetRef.cs`, `MaterializeContext.cs`,
  `MaterializerAdapter.cs`, `RawBytesDeserializer.cs`, `RuntimeAssemblyMarker.cs`,
  `RuntimeIntegrityChecker.cs`, `TaskWorkScheduler.cs`.
- **Tests:** `tests/HereticalSolutions.AssetPipeline.Runtime.Tests/` — 88 NUnit tests
  re-hosted from the pinned family test fixtures (adapted, see below) plus the test-local
  archive carriers. The source's 3 file-archive/bake-gate tests are re-included against the
  landed `AssetPipeline.Archives` family (owner-approved 2026-12-17); the 2 `Tests.PlayMode`
  tests need Unity (no Unity payload).

## D-015 target correction and naming

The batch assignment originally proposed `modules/AssetPipeline.V3.Runtime` /
`HereticalSolutions.AssetPipeline.V3.Runtime`; per D-015 (strip the generation segment from
every product-owned name) the module landed as **`modules/AssetPipeline.Runtime`** with
package **`HereticalSolutions.AssetPipeline.Runtime`** and namespace
**`HereticalSolutions.AssetPipeline.Runtime`**. The source files reference the family
contracts as bare names resolved by C# enclosing-namespace walk: the source namespace
`HereticalSolutions.AssetPipeline.V3.Runtime` walked up to `HereticalSolutions.AssetPipeline.V3`;
the target namespace `HereticalSolutions.AssetPipeline.Runtime` walks up to
`HereticalSolutions.AssetPipeline` — the landed contracts namespace — so every reference
resolves without `using` additions or aliases.

**Same-name collision caveat:** the six link type names (`VFSLink`, `OSLink`, `RTLink`,
`Symlink`, `Hardlink`, `Chainlink`) also exist in the V1-generation
`HereticalSolutions.AssetPipeline.Persistence` module's `HereticalSolutions.AssetPipeline`
namespace (same bare names, different generation, per the D-015 analysis). This module's
sources never import that namespace, so there is no ambiguity inside the module; a consumer
that imports both `HereticalSolutions.AssetPipeline` (Persistence) and this module's types
must qualify the link names by their declaring namespace.

## Relationship to the landed AssetPipeline modules

- Consumes `HereticalSolutions.AssetPipeline.Interfaces` 0.1.0-alpha.1 (27 contracts,
  `HereticalSolutions.AssetPipeline` namespace) by project reference: `IAssetArchive`,
  `IAssetRuntime`, `IAssetRef<T>`, `IAsyncAssetRef<T>`, `IPayloadDeserializer`,
  `IWorkScheduler`, `IAssetMaterializer<TPayload,TProduct>`, `IRuntimeIntegrityChecker`,
  the link record types, the manifest carriers, and the typed exceptions.
- The archive implementations (`FileArchive`, `InMemoryArchive`, the bake-time writer) are
  the not-yet-landed `AssetPipeline.Archives` candidate. This module consumes the archive
  contracts only; the test suite drives the runtime through test-local carriers of the
  landed contracts (`TestArchive`/`TestManifest`) instead of importing the sibling family.

## Test re-hosting (adapted, disclosed)

The pinned family test folder `AssetPipelineV3.Tests` holds 273 `[Test]` methods; 88 belong
to the 8 Runtime fixtures. The source fixtures build their archives through the
not-yet-landed `.Archives` family (`InMemoryArchive`, `ArchiveManifest`, `ArchiveFormat`,
`XxHash64`, the bake-time writer), so they could not be imported verbatim. The 8 fixtures
are re-hosted **adapted** (D-047 pattern): every test name and assertion is preserved
verbatim; the only changes are the D-015 namespace/using strip, the `InMemoryArchive` →
test-local `TestArchive` rename, and the two deterministic helper members the fixtures
consume (`ArchiveTestHelpers.DeterministicGuid/DeterministicBytes`, re-hosted unchanged).
Three tests originally excluded for the un-landed `.Archives` family are re-included
(owner-approved 2026-12-17, now that `AssetPipeline.Archives` landed):
`AssetRuntimeRefCountTests.Acquire_LoadsActualBytes_FromFileArchive`,
`AssetRuntimeRefCountTests.Acquire_CompressedEntry_LoadsActualBytes`, and
`AssetRuntimeDependencyTests.BakeTime_CycleRejection_WriterThrows`. The bake helpers are
re-hosted against the landed Archives writer and the test project references
`AssetPipeline.Archives`; runtime test count 85 → 88, all pass. Test doc comments keep their
source vocabulary (tests are not shipped; the InputManagement/WorldStreaming precedent).

## Build and verify

```bash
dotnet restore modules/AssetPipeline.Runtime/tests/HereticalSolutions.AssetPipeline.Runtime.Tests/HereticalSolutions.AssetPipeline.Runtime.Tests.csproj --locked-mode
dotnet test modules/AssetPipeline.Runtime/tests -c Release
python3 eng/verify-module.py modules/AssetPipeline.Runtime
python3 eng/release-manifest.py --verify
python3 eng/import-module.py modules/AssetPipeline.Runtime --verify --source "<unity-source-repo>"
```