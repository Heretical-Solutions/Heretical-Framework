# Heretical Solutions AssetPipeline.ResourceHandling

Engine-independent resource-handle registries for engine-free .NET: typed handle-based resource
allocation over a key/value repository, with free-handle recycling, optional pooled resources,
and a semaphore-guarded concurrent variant. The implementation consumes the accepted
`HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces` contract plus the landed
`HereticalSolutions.Repositories.Interfaces`, `HereticalSolutions.Logging.Interfaces`, and
`HereticalSolutions.ObjectPools.Interfaces` contracts. It has no Unity, third-party, or native
dependency.

## Package

- `HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces`: the
  `IResourceHandleRegistry<TResource, THandle>` contract — `Has`, `Get`, `TryGet`,
  `TryAllocate`, `Remove`, `TryRemove`, and the `AllHandles`/`AllResources` enumeration surfaces,
  with `TResource : class` and `THandle : struct`. BCL-only; zero declared dependencies.
- `HereticalSolutions.AssetPipeline.ResourceHandling`: the three registry implementations —
  `ResourceHandleRegistry<TResource, THandle>` (repository-backed allocation with a free-handle
  queue and a caller-supplied handle-allocation delegate),
  `ResourceHandleRegistryWithPool<TResource, THandle>` (resources popped from and pushed back to
  an `IPool<TResource>`), and
  `ConcurrentResourceHandleRegistryWithPool<TResource, THandle>` (the pooled variant guarded by a
  caller-supplied `SemaphoreSlim`, with snapshot enumeration). It depends on
  `HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces`,
  `HereticalSolutions.Repositories.Interfaces`, `HereticalSolutions.Logging.Interfaces`, and
  `HereticalSolutions.ObjectPools.Interfaces` at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.AssetPipeline.ResourceHandling` is unchanged from the pinned source (no
generation suffix to strip); original identifiers remain only in `sourcePath`/provenance (see the
dossier).

## Example

```csharp
using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.ResourceHandling;
using HereticalSolutions.Repositories;

// registry, repository, free-handle queue, allocation delegates, and logger
// come from the composition root; the registry itself is engine-free.
IResourceHandleRegistry<Mesh, int> registry = new ResourceHandleRegistry<Mesh, int>(
    repository,
    new Queue<int>(),
    lastAllocated => lastAllocated + 1,
    () => new Mesh(),
    logger);

if (registry.TryAllocate(out int handle, out Mesh mesh))
{
    // ... use the resource ...
    registry.Remove(handle); // the handle recycles into the free-handle queue
}
```

## Scope

This module is the contracts/implementation split (D-026/D-027) of the source
`Asset pipeline.Resource handling.Interfaces` + `Asset pipeline.Resource handling` folders: one
contracts package and one implementation package inside the single module
`modules/AssetPipeline.ResourceHandling`. The sibling Asset pipeline families
(`Dependencies`, `File management (WIP)`, `Resource management (WIP)`, `Resource management.Interfaces`,
`Virtual file system*`, and the whole `Asset pipelineV2` family) are separate, unmigrated
candidates. There is no DI binder in the source folders, so no `.DI` package lands.

## Verification

From the product repository root:

```sh
python3 eng/verify-module.py modules/AssetPipeline.ResourceHandling
```

Builds both packages on `net10.0`, runs the authored contract-shape and behavioural tests,
inspects package/provenance, and compiles an interface-only consumer (exact 1-package closure)
and an implementation consumer (exact declared closure) against the produced `.nupkg` files
through a local feed. See the
[module dossier](../../docs/migration/modules/assetpipeline-resourcehandling.md).