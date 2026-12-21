# HereticalSolutions.Navmesh

Engine-independent navmesh generation and pathfinding core for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Navmesh`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- License: MIT
- Runtime dependencies: `HereticalSolutions.Navmesh.Interfaces`,
  `HereticalSolutions.Pathfinding.Navmesh.Interfaces`,
  `HereticalSolutions.Logging.Interfaces` (all `0.1.0-alpha.1`),
  `DotRecast.Core`, `DotRecast.Recast`, `DotRecast.Detour` (all `[2026.1.3]`;
  `DotRecast.Recast`/`DotRecast.Detour` depend on `DotRecast.Core`; the three
  DotRecast packages have no other transitive dependencies)

Contains the Recast/DotRecast navmesh pipeline: voxelization with per-source
area stamping, contour/polygon/detail-mesh extraction, off-mesh links, the
pure-data baked-navmesh result (`RecastNavmesh`), the Detour-backed queryable
navmesh (`DetourNavmesh`: snap, tile-data encode/decode, build-once caching),
and the stateless Detour pathfinder (`DetourPathfinder`: corridor search,
straight path, area mask and per-area costs, off-mesh legs, partial-path
reporting). It does not contain the contracts (separate `.Interfaces`
packages), the Unity integrations, the samples, the superseded predecessor
family, `.meta` files, asmdefs, or the discarded `Core` assembly.

## Example

```csharp
using System.Numerics;

using HereticalSolutions.Navmesh;
using HereticalSolutions.Pathfinding.Navmesh;

var builder = new RecastNavmeshBuilder(logger);
INavmesh navmesh = builder.Build(bounds, new NavmeshSettings(), geometrySource);

IQueryableNavmesh queryable = ((IDetourNavmeshSource)navmesh).CreateQueryable();
IPathfinder finder = new DetourPathfinder(logger);

IPathResult result = finder.FindPath(
    new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
    queryable);

if (result.IsSuccess)
{
    // result.Corners: traversal-order corners; result.Length: real path length.
}

byte[] tileData = ((DetourNavmesh)queryable).EncodeTileData(); // persistence
```

## Scope

This module is the engine-independent core of the Navmesh + Pathfinding family
(family-inventory B.15): the source `NavmeshV2` and `PathfindingV2.Navmesh`
folders land as ONE cohesive core package because the two source folders are
circularly coupled (the bake result builds its queryable, and the queryable
consumes the bake result's internal build output) and, at the pinned source
revision, compile into the single legacy `Core` umbrella assembly together.
Splitting them into two packages would require either a circular package
dependency (not possible) or a public-API redesign (out of scope); see the
dossier for the full analysis. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy;
original identifiers remain only in `sourcePath`/provenance. The source used
`Silk.NET.Maths.Vector3D<float>` for positions; the owner-approved
public-surface redesign recorded for `HereticalSolutions.Navmesh.Interfaces`
propagates to this family, so positional data uses `System.Numerics.Vector3`
and the package carries no Silk.NET dependency. The Unity integrations, the
UI adapters, and the superseded predecessor family are separate migration
candidates. There is no DI registration in the source core (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Navmesh
```

Builds the package on `net10.0`, runs the re-hosted source test suite
(builder, validation, and pathfinder fixtures), and inspects
package/provenance.

See the [module dossier](../../docs/migration/modules/navmesh-pathfinding-core.md).