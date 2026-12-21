# HereticalSolutions.MeshGeneration.Interfaces

Engine-independent mesh generation contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.MeshGeneration.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Math`, `HereticalSolutions.Splines.Interfaces` (first-party contracts packages)
- License: MIT

Contains the mesh-generation contract surface: the primitive-kind enum (`EPrimitive`), the mesh
factory and lattice contracts (`IMeshFactory`, `ILattice`), the 2D profile contract (`IProfile2D`)
with its built-in `CircleProfile`, `RectangleProfile`, and `PolylineProfile` implementations and
the `ProfileOps` arc-length math, the fluent `MeshBuilder`, and the engine-agnostic `MeshData`
interchange (positions, normals, tangents, UVs, colors, triangle indices, submeshes, cached
bounds). It does not contain the mesh generators, deformers, IO serialization, Unity integration,
test suites, `.meta` files, or asmdefs — those land with the core module candidates.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.MeshGeneration;

IProfile2D profile = new CircleProfile(0.5f, 16);

// `factory` comes from the mesh generation implementation package.
MeshData extrusion = factory.Extrude(profile, depth: 2f);

MeshBuilder builder = new MeshBuilder();
int a = builder.AddVertex(new Vector3(0f, 0f, 0f));
int b = builder.AddVertex(new Vector3(1f, 0f, 0f));
int c = builder.AddVertex(new Vector3(0f, 1f, 0f));
builder.AddTriangle(a, b, c);
MeshData triangle = builder.Build();
```

## Scope

This package is the contracts boundary of the Mesh generation family (D-026/D-027): the source
`Mesh generation.Interfaces` folder is imported as its own top-level module (D-101). The source
namespace is already `HereticalSolutions.MeshGeneration` (no generation suffix), so no D-015
strip applies; original identifiers remain only in `sourcePath`/provenance (see the dossier). The
core implementation (generators, deformers), its test suite, the Unity integration, and the IO
satellites are separate migration candidates. There is no DI binder in the source contracts
(D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/MeshGeneration.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (this package plus its two
first-party contracts dependencies).

See the [module dossier](../../docs/migration/modules/meshgeneration-interfaces.md).