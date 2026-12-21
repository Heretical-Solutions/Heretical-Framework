# HereticalSolutions.Pathfinding.Navmesh.Interfaces

Engine-independent contracts for Heretical Framework navmesh pathfinding.

## Package

- Package ID: `HereticalSolutions.Pathfinding.Navmesh.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Navmesh.Interfaces`
  (`0.1.0-alpha.1`; BCL only otherwise)
- License: MIT

Contains the pathfinding contract surface: the queryable-navmesh contract
(`IQueryableNavmesh`: validity, bounds, snap, lifetime), the
bake-result-to-queryable source contract (`IDetourNavmeshSource`), the
stateless pathfinder contract (`IPathfinder`), the immutable path-result
contract (`IPathResult`), and the value/enum contracts (`PathRequest`,
`PathCorner`, `PathStatus`, `PathfindingQuerySettings`). Positional data uses
`System.Numerics.Vector3` per the product policy for engine-independent code.
It does not contain the pathfinding implementation (DotRecast/Detour-dependent
core), its tests, the Unity integrations, `.meta` files, asmdefs, or the
discarded `Core` assembly.

## Example

```csharp
using System.Numerics;

using HereticalSolutions.Pathfinding.Navmesh;

// `finder` comes from the pathfinding core package; `queryable` from a baked
// navmesh's CreateQueryable().
IPathfinder finder = ...;
IQueryableNavmesh queryable = ...;

IPathResult result = finder.FindPath(
    new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
    queryable);

switch (result.Status)
{
    case PathStatus.Success:
        // result.Corners / result.Length describe the full path.
        break;
    case PathStatus.Partial:
        // An explicitly reported partial path — never silently truncated.
        break;
}
```

## Scope

This package is the contracts boundary of the Pathfinding.Navmesh family
(family-inventory B.15): the source contracts folder is imported as its own
module, per the product rule that source `.Interfaces` and implementation
folders remain separate packages. The landing of the core module was blocked
on these contracts (both cores reference them), so they land together with the
core in this batch; see the dossier. The target namespace and package
identifiers drop the source generation suffix per the product generation-suffix
policy; original identifiers remain only in `sourcePath`/provenance. The
source contracts used `Silk.NET.Maths.Vector3D<float>` for positions; an
owner-approved public-surface redesign (the one recorded for
`HereticalSolutions.Navmesh.Interfaces`) propagates to this family, replacing
it with `System.Numerics.Vector3` so the contracts stay BCL-only. The
pathfinding core implementation, its tests, the Unity integrations, and the
superseded predecessor family are separate migration candidates. There is no
DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Pathfinding.Navmesh.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects
package/provenance, and compiles an interface-only consumer with the exact
declared closure (this package and `HereticalSolutions.Navmesh.Interfaces`).

See the [module dossier](../../docs/migration/modules/navmesh-pathfinding-core.md).