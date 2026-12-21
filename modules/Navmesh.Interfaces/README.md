# HereticalSolutions.Navmesh.Interfaces

Engine-independent contracts for Heretical Framework navmesh generation.

## Package

- Package ID: `HereticalSolutions.Navmesh.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT

Contains the navmesh contract surface: the generated-navmesh data contract (`INavmesh`), the
builder contract (`INavmeshBuilder`), the materialized build-input contracts
(`INavmeshGeometrySource`, `NavmeshVertexSource`, `OffMeshLinkDefinition`), the read-only
settings view (`INavmeshSettings`), and the value/constant contracts (`NavmeshBounds`,
`NavmeshPolygon`, `NavmeshBakeInfo`, `NavmeshAreas`). Positional data uses
`System.Numerics.Vector3` per the product policy for engine-independent code. It does not
contain the navmesh generation implementation (Recast/DotRecast-dependent), its tests, the
Unity integrations, the pathfinding layer, `.meta` files, asmdefs, or the discarded `Core`
assembly.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Navmesh;

// `builder` comes from the navmesh generation implementation package.
INavmeshBuilder builder = ...;
NavmeshBounds bounds = new NavmeshBounds(Vector3.Zero, new Vector3(100f, 20f, 100f));
INavmeshSettings settings = ...; // from the builder package's settings POCO
INavmeshGeometrySource source = ...; // materialized triangles + off-mesh links

INavmesh navmesh = builder.Build(bounds, settings, source);
if (navmesh.IsValid)
{
    foreach (NavmeshPolygon polygon in navmesh.Polygons)
    {
        // polygon.Area compares against NavmeshAreas.Walkable / NotWalkable.
    }
}
```

## Scope

This package is the contracts boundary of the Navmesh family (D-026/D-027): the source
contracts folder is imported as its own module. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy; original
identifiers remain only in `sourcePath`/provenance (see the dossier). The source contracts
used `Silk.NET.Maths.Vector3D<float>` for positions; an owner-approved public-surface
redesign replaces it with `System.Numerics.Vector3` so the contracts stay BCL-only. The
navmesh core implementation, its test suite, the Unity integrations, and the superseded
predecessor family are separate migration candidates. There is no DI binder in the source
contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Navmesh.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects
package/provenance, and compiles an interface-only consumer with the exact declared closure
(the package itself).

See the [module dossier](../../docs/migration/modules/navmesh-interfaces.md).