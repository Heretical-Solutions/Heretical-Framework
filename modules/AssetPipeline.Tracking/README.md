# HereticalSolutions.AssetPipeline.Tracking

Engine-independent scan-on-demand asset-file tracking for Heretical Framework: tracker roots
marked with a `.tracker-root` JSON config file, gitignore-style include/exclude rules, sibling
`.assetmeta` identity metadata (stable guid + SHA-256 content hash + VFS coordinate), and
change classification (Created/Updated/Moved/Renamed/Deleted) with duplicate
archive-coordinate detection.

## Package

- Package ID: `HereticalSolutions.AssetPipeline.Tracking`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT (first-party code)

Contains the source `AssetPipelineV3.Tracking` folder (13 `.cs` files at the pinned revision):
the `AssetTracker` scan orchestrator, the `AssetMetadata`/`AssetMetadataStore` identity model,
the `TrackerRoot`/`TrackerRootConfig`/`TrackerRootConfigStore` root configuration, the
`TrackingRules` gitignore-style glob matcher, the `AssetHasher` content hashing, the
`TrackingJson` deterministic JSON writer/reader, the `AssetChangeEvent`/`AssetChangeEventQueue`
event surface, the `IGuidAllocator`/`SystemGuidAllocator` guid injection point, and the typed
exception family (`TrackingException`, `TrackingMetadataFormatException`,
`DuplicateVfsPathException`). It does not contain the `.meta` sidecars, the source asmdef, or
the sibling `AssetPipelineV3.*` families (`.Interfaces`, `.Archives`, `.Runtime`, `.Processing`,
`.Baking`, `.Remote`, `.Unity`, `.Unity.Editor`, `.Tests`, `.Tests.PlayMode` — separate
candidates).

The source namespace `HereticalSolutions.AssetPipeline.V3.Tracking` carried a generation
suffix; per D-015 the landed namespace, assembly, and package identifiers are
`HereticalSolutions.AssetPipeline.Tracking` (original identifiers remain only in
`sourcePath`/provenance — see the dossier). The source asmdef's `AssetPipelineV3.Interfaces`
reference is used by no file in the folder (every using is `System.*`), so the package declares
zero dependencies. Shipped `///` documentation carries no migration/generation vocabulary
(D-049); the source's `spec §` references are preserved (landed precedent). There is no DI
binder and no factory: the source folder declares neither, so the module is binder-less
(D-017).

## Example

```csharp
using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Tracking;

string projectRoot = Path.Combine(Path.GetTempPath(), "demo");
string rootFolder = Path.Combine(projectRoot, "assets");

Directory.CreateDirectory(rootFolder);
File.WriteAllText(Path.Combine(rootFolder, AssetTracker.MarkerFileName), string.Empty);

var tracker = new AssetTracker(projectRootPath: projectRoot);

if (!tracker.TryRegisterTrackerRoot(rootFolder, out TrackerRoot root))
    throw new Exception("Tracker-root registration failed.");

File.WriteAllText(Path.Combine(rootFolder, "hero.fbx"), "mesh");

tracker.Scan();
tracker.Events.OnEvent += e => Console.WriteLine(e);
tracker.Events.Drain();

AssetMetadata metadata = tracker.GetMetadata(Path.Combine(rootFolder, "hero.fbx"));
// metadata.Guid is the stable asset identity; metadata.ContentHash is its SHA-256.
```

## Behavior contracts

- Scans are on-demand: there is no live `FileSystemWatcher`. Call `Scan` explicitly, then
  `AssetChangeEventQueue.Drain` to deliver the queued batch; `Drain` delivers and clears,
  `Clear` drops without delivering.
- A file's guid lives in its sibling `.assetmeta` and survives moves/renames while the
  metadata travels with it. When a tracked file disappears and an untracked file appears, a
  `.assetmeta` at the new location (guid identity) or identical content with the source also
  gone (hash identity) classifies the pair as a relocation; otherwise it falls back to
  Deleted + Created. A paired relocation within the same parent folder is `Renamed`, across
  folders `Moved`.
- `Ignore`/`Include` patterns are gitignore-style: slash-free patterns match the file name at
  any depth, `*`/`?` are single-segment wildcards, `**` crosses directories, and an `Include`
  overrides an `Exclude`. The default rules skip Unity `.meta`, `.assetmeta`, and
  `.tracker-root` files.
- Metadata and config JSON is written by the deterministic `TrackingJson` writer (byte-stable
  field order, no whitespace, minimal escaping). Loading rejects malformed JSON and schemas
  newer than the build supports (`TrackingMetadataFormatException`) and skips unknown members
  for forward compatibility.
- Duplicate archive coordinates are detected across all registered roots, keyed on the
  composite `(vfsPath, pathInsideVFS)`; a collision throws `DuplicateVfsPathException` naming
  the coordinate and the offending guids.
- Fresh guids come from the injected `IGuidAllocator` (default `SystemGuidAllocator`, backed by
  `System.Guid.NewGuid`); hosts may inject a `UUID.Generation`-backed allocator through the
  `AssetTracker` constructor.

## Scope

This module lands the engine-free `AssetPipelineV3.Tracking` folder as the single package
above. The source folder is one assembly with no separate `.Interfaces` folder, so no
contract/implementation split applies; the `IGuidAllocator` seam is a constructor injection
point, not a package boundary. The target namespace and package identifiers drop the source
generation suffix per the product generation-suffix policy (D-015); original identifiers remain
only in `sourcePath`/provenance (see the dossier `docs/migration/modules/assetpipeline-tracking.md`).
The sibling `AssetPipelineV3.*` families, the superseded V1 `Asset pipeline*` and V2
`Asset pipelineV2*` families (including the V2 asset watcher, whose live-watch concept this
scan-on-demand tracker replaces), and the family-wide `AssetPipelineV3.Tests` folder (only its
Tracking-exclusive `AssetTrackerTests.cs` is re-hosted) are separate migration candidates.
There are no `.meta` files, asmdefs, or Unity references in this module.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/AssetPipeline.Tracking
```

Builds the package on `net10.0`, runs the re-hosted source lifecycle tests plus the authored
contract-shape and behavioral tests, inspects package/provenance, and compiles a consumer
(exact 1-package closure).