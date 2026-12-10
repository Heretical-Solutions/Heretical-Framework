# Heretical Solutions Networking.FileTransfer

Engine-independent file transfer for engine-free .NET: an engine-agnostic contract surface (transfer requests/snapshots, the versioned checkpoint DTO, serializer/store seams, protocol/storage/sink interfaces, and acquisition/checksum enums) plus the engine-free core (HTTP range/stream pipelines, an atomic `.ftxmeta` checkpoint store, streaming checksum verification, positional file storage, a pooled network→disk buffer, and the transfer client/actor runner). The implementation uses the BCL (`System.Net.Http`, `System.Net.Sockets`, `System.IO`, `System.Security.Cryptography`, `System.Buffers`) and first-party `HereticalSolutions.Logging.Interfaces` only; no Unity, DI, native, third-party, or PersistenceV3 dependency is required.

## Packages

- `HereticalSolutions.Networking.FileTransfer.Interfaces`: `TransferRequest`, `TransferSnapshot`, `TransferCheckpoint`/`CheckpointChunkEntry`, `PersistedTransferDescriptor`, `FileTransferSettings`, `ProbeResult`, `RangeFetchResult`, the acquisition/checksum/chunk/status/outcome enums, and the `ITransferClient`/`IProtocolHandler`/`IPositionalSink`/`ITransferStorage`/`ICheckpointStore`/`ICheckpointSerializer` contracts. No first-party dependency.
- `HereticalSolutions.Networking.FileTransfer`: the implementation (`TransferClient`, `TransferJobRunner`, `HttpProtocolHandler`, `CheckpointStore`, `CheckpointJsonSerializer`, `CheckpointRestoreLogic`, `ChecksumVerifier`, `PositionalFileStorage`, `BufferPool`, `ChunkWindowScheduler`, `SnapshotPublisher`, `SpeedMeter`, `TransferErrorClassifier`). It depends on Networking.FileTransfer.Interfaces and Logging.Interfaces at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. The source `HereticalSolutions.Networking.FileTransfer.V2` namespace is normalized to `HereticalSolutions.Networking.FileTransfer` (D-015); no `AllowUnsafeBlocks` is enabled (the core is fully safe).

## Behavior contracts

- Acquisition is decided by a probe: a complete response (KnownSize) or a range-capable response (RangeDiscovery) is resumable; a non-range server falls back to the non-resumable Stream pipeline when allowed.
- Checkpoints are written atomically as `<destination>.ftxmeta` (full `.ftxmeta.tmp`, then replace) so a crash never leaves a half-written checkpoint. Unforced saves within `CheckpointMinIntervalMs` are throttled; pause/cancel/finalize force a write. There is no whole-body timeout; only the connect/probe has a timeout.
- `CheckpointStore.TryLoad` never throws: a missing, corrupt, version-mismatched, or Stream-mode checkpoint returns null (logged). `DiscoverPersisted` scans a directory non-recursively for resumable `.ftxmeta` descriptors.
- `CheckpointRestoreLogic.Evaluate` is pure: a destination that does not match the checkpoint (or that grew past the chunk-map high-water mark) yields `FreshStartRequired`; a consistent pre-allocated KnownSize/RangeDiscovery-complete file or a partial RangeDiscovery frontier yields `Resume`.
- `ChecksumVerifier` streams the file (128 KB blocks, no whole-file buffering) and supports MD5/SHA1/SHA256, with an empty result for `None`.
- `CheckpointJsonSerializer` is a deterministic JSON codec behind `ICheckpointSerializer` (fixed field order, unknown fields ignored on read, unsupported schema versions rejected). It is the documented interim seam until PersistenceV3 is referenceable (D-039); the `// TODO(PersistenceV3)` marker is the swap point.
- Snapshots are immutable: consumers observe jobs only through `TransferSnapshot` copies, and snapshot events are raised on thread-pool threads (marshalling is the consumer's responsibility).

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Networking.FileTransfer
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/networking-filetransfer-verification.md` for actual results and `docs/migration/modules/networking-filetransfer.md` for the approved migration scope. The Unity adapter (`Networking.FileTransferV2.Unity`), its three coupled tests, UPM/Unity execution, live CI, publication, and real-feed verification are not included.
