# HereticalSolutions.AssetPipeline.Remote

**Status:** migrated (implemented-awaiting-review)

The remote archive source for the HereticalSolutions Asset Pipeline: cache-first mounting of
remote archives over the file-transfer layer, with two-layer integrity (transport whole-file
checksum verification plus the archive format's own magic/version/directory/payload checks),
resume-aware downloads, a content-addressed local cache store with a persisted versioned JSON
index, an optional direct ranged-read archive source over an injectable HTTP range-fetch seam,
and a thread-safe asynchronous remote-open handle with progress/result/cancel semantics.

Lineage: imported from the pinned Unity source repository revision
`e095e8099479b0028f83e968934f43380af4cd0d` (`develop`). The exact source folder, per-file
hashes, and the migration changes are recorded in `migration.json` and the module dossier
`docs/migration/modules/assetpipeline-remote.md`. The source folder's 11 `.cs` files are
imported under D-015 generation-suffix stripping; the `.asmdef`/`.meta` sidecars are excluded
(the product projects replace them). The prerequisite families landed first:
`HereticalSolutions.AssetPipeline.Interfaces`, `HereticalSolutions.AssetPipeline.Archives`,
`HereticalSolutions.Networking.FileTransfer.Interfaces`, and
`HereticalSolutions.Networking.FileTransfer` are consumed by project reference.

## What this package contains

- **Package:** `HereticalSolutions.AssetPipeline.Remote` **0.1.0-alpha.1**, `net10.0`
  (D-103: net10.0 only), C# 9 pinned by the root `Directory.Build.props`. Pure BCL plus the four
  landed first-party project references above. No third-party dependency: no notices or ledger
  changes.
- **Source:** 11 files in `src/HereticalSolutions.AssetPipeline.Remote/` —
  `IAsyncArchiveOpen.cs`, `IHttpRangeFetch.cs`, `HttpClientRangeFetch.cs`,
  `RemoteArchiveSettings.cs`, `RemoteArchiveSource.cs`, `RemoteArchiveCacheStore.cs`,
  `RemoteCacheIndexException.cs`, `RemoteCacheJson.cs`,
  `RemoteRangedArchiveSource.cs`, `RemoteRangedStream.cs`,
  `RemoteArchiveOpenHandle.cs`.
- **Tests:** `tests/HereticalSolutions.AssetPipeline.Remote.Tests/` — 22 NUnit tests re-hosted
  from the pinned family test fixtures (adapted, see the dossier) plus 12 authored tests for the
  cache-index JSON codec and the default HTTP ranged fetcher. 34 tests total, all passing.

## Behavior contracts

- **Two sources, one archive surface.** `RemoteArchiveSource` implements
  `IAssetArchiveSource` over URI-form `ArchiveLocator`s: it downloads through an injected
  `ITransferClient` (resumable via the transfer layer's persisted checkpoints), verifies
  integrity at two independent layers, and mounts a `FileArchive` over the cached bytes.
  `RemoteRangedArchiveSource` is the opt-in alternative that maps lazy archive reads to HTTP
  range requests through the injected `IHttpRangeFetch` seam — no cache copy, no transfer job,
  archive-layer integrity only; on a WAN the per-read latency dominates and the cache-first
  source is the correct choice.
- **Cache-first with eviction.** The cache store maps each URL to a content-addressed file
  (`sha256(url)` + `.ap3cache`) plus one entry in `cache-index.json`. An entry is persisted only
  after the transfer layer verified the whole-file checksum (transport integrity). A cached copy
  is reused only when the entry's expectation (checksum + algorithm) matches the current open and
  the file exists at the recorded length; anything else evicts the entry and refetches. A cached
  copy that fails the archive format's own checks is evicted and refetched; a malformed index is
  quarantined and the cache starts empty.
- **Trust-on-first-use vs host-pinned expectation.** `RemoteArchiveSettings.ExpectedChecksum`
  (hex, algorithm per `ExpectedChecksumType`, SHA-256 by default) is passed to the transfer layer
  and recorded in the index; a TOFU entry records the transport-verified SHA-256 observed at
  download time. A TOFU entry never satisfies a later host-pinned expectation.
- **Async handle semantics.** `OpenAsync` returns an `IAsyncArchiveOpen` whose terminal states
  (completed/faulted/cancelled) are race-exclusive behind an internal gate. `Result()` transfers
  ownership of the opened archive exactly once; cancelling or disposing before the transfer
  disposes any already-opened archive and cancels the in-flight transfer (best effort). All
  members are safe from any thread and idempotent where sensible.
- **Ranged fetch discipline.** `HttpClientRangeFetch` serves all requests through one shared
  `HttpClient`; the server must honor ranged requests — a non-206 answer to a ranged request
  throws. `RemoteRangedStream` is sync-over-async by design (the archive read contract is
  synchronous) and must never capture a caller's synchronization context.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/AssetPipeline.Remote
```

The verifier performs locked restore, Release builds (0 warnings), the 34 NUnit tests, package
production and inspection, and provenance verification against the pinned source revision. See
`docs/migration/modules/assetpipeline-remote.md` for the approved migration scope and results.
The consumer closure includes the third-party `K4os.Compression.LZ4` package (transitive via
`HereticalSolutions.AssetPipeline.Archives`), so the automated local-feed consumer case is
deferred to the publication pipeline per the landed Archives precedent; the exact closure spec is
recorded in the dossier. Publication, real-feed restore, and Unity/UPM execution (the family's
Unity layer is a separate future candidate) are not included.