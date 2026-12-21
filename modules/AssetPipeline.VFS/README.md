# HereticalSolutions.AssetPipeline.VFS

Engine-independent virtual file system for Heretical Framework: an in-memory VFS whose backing
super block is a growable byte array, with dentry/inode metadata, glob listing, and byte/stream
read/write access.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.AssetPipeline.VFS.Interfaces` | The VFS contract surface: `IReadOnlyVFS` (read-only navigation, existence probes, glob listing, byte/stream reads), `IVFS` (mutable create/write/delete/move/copy/rename plus capacity accounting), `IVFSPersistence` (archive save/load), and the `IVFSDentry`/`IVFSHeader`/`IVFSInode` metadata contracts. |
| `HereticalSolutions.AssetPipeline.VFS` | The `MemoryVFS` in-memory implementation and the `VFSDentry`/`VFSHeader`/`VFSInode` concrete metadata records. |

Both packages target `net10.0` (D-103), are MIT-licensed, and depend only on the BCL and their
sibling package: `HereticalSolutions.AssetPipeline.VFS.Interfaces` has zero first-party
dependencies; `HereticalSolutions.AssetPipeline.VFS` declares exactly one dependency, its own
`.Interfaces` package. There is no DI binder and no factory: the source family declares neither,
so the module is binder-less (D-017).

## Example

```csharp
using System.Text;
using HereticalSolutions.AssetPipeline.VFS;

var vfs = new MemoryVFS("assets");

vfs.TryCreateDirectory("/models", out _);
vfs.TryWriteAllBytes("/models/hero.txt", Encoding.UTF8.GetBytes("hello"));

if (vfs.TryReadAllBytes("/models/hero.txt", out var data))
{
    // data == "hello"
}

foreach (var file in vfs.GetFiles("/models", "*.txt"))
{
    // "/models/hero.txt"
}
```

## Behavior contracts

- `MemoryVFS` stores file contents contiguously in a growable data region. Writes append at the
  end of the used region and the blob doubles when capacity is exceeded; overwriting a file or
  deleting entries does not compact or reclaim the old slot, so `TotalBytesUsed` keeps growing
  and `TotalCapacity` only ever grows.
- Paths are normalized to absolute `/`-separated form; `""`, `"/"`, and trailing separators all
  address the root. `TryCreateDirectory` is idempotent and creates missing parents; creating a
  directory over an existing file (or a file over an existing directory) fails.
- `TryOpenWrite` returns a buffering stream that commits its contents on dispose through
  `TryWriteAllBytes`; `TryOpenRead` returns a seekable read-only stream over the stored bytes.
- `GetFiles`/`GetDirectories` apply `*`/`?` glob matching over direct children and return
  normalized absolute paths.
- The `IVFSPersistence` contract is shipped, but its binary serializer implementation
  (the source `Asset pipelineV2.VFS.Persistence` folder) is a separate migration candidate and
  is not part of this module.

## Scope

This module is the contracts/implementation split (D-026/D-027) of the engine-free VFS family:
the source `Asset pipelineV2.VFS.Interfaces` and `Asset pipelineV2.VFS` folders land as the two
packages above. The target namespace and package identifiers drop the source generation suffix per
the product generation-suffix policy; original identifiers remain only in `sourcePath`/provenance
(see the dossier). The `Asset pipelineV2.VFS.Persistence` serializer, the sibling
`Asset pipelineV2` family (asset importers, asset manager, post processors, asset watcher,
persistence, Unity), the superseded predecessor `Asset pipeline.Virtual file system` family, and the
`AssetPipelineV3` family are separate migration candidates. There are no `.meta` files, asmdefs,
or Unity references in this module.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/AssetPipeline.VFS
```

Builds both packages on `net10.0`, runs the authored contract-shape and behavioral tests,
inspects package/provenance, and compiles an interface-only consumer (exact 1-package closure)
and an implementation consumer (exact 2-package closure) through a local feed. See the
[module dossier](../../docs/migration/modules/assetpipeline-vfs.md).