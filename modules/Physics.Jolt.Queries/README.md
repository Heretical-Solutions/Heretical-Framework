# HereticalSolutions.Physics.Jolt.Queries

Engine-independent Jolt Physics query surface for the Heretical Framework: narrow-phase ray
casts, shape sweeps, and overlap queries with contact geometry and surface normals, plus the
parameterized shape-definition builder, implemented over the official `JoltPhysicsSharp`
bindings.

## Package

- Package ID: `HereticalSolutions.Physics.Jolt.Queries`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `JoltPhysicsSharp` `[2.26.0]` (third-party, MIT; pulls the transitive
  native package `JoltPhysics.Native` `1.3.0`, which carries the `libjoltc`/`joltc` runtimes
  assets per RID). No first-party dependencies.
- License: MIT (first-party code); the third-party Jolt bindings and native engine remain
  under their own MIT licenses, recorded in the product notices

Contains the query surface `JoltQueries` (`Raycast`, `RaycastAll`, `SphereCast`, `BoxCast`,
`CapsuleCast`, `OverlapPoint`, `OverlapSphere`) with the `JoltHit` result, and the
shape-definition builder `JoltShapeDef` with `JoltShapeKind` (box, sphere, capsule, cylinder,
tapered capsule, tapered cylinder, plane, convex hull, triangle mesh). It does not contain the
JoltPhysicsSharp interop assemblies, the native `libjoltc` binaries, the Unity integration
(the engine host, components, joints, character controller, and sensor surface are a separate
adapter), `.meta` files, or asmdefs; the native library arrives only as the declared package's
resolved `runtimes` assets.

## Example

```csharp
using System.Collections.Generic;
using System.Numerics;
using HereticalSolutions.Physics.Jolt;
using JoltPhysicsSharp;

// Query any running PhysicsSystem (the engine lifecycle over Jolt's PhysicsSystem lives in
// HereticalSolutions.Physics.Jolt.Primitives).
if (JoltQueries.Raycast(system, new Vector3(0f, 5f, 0f), Vector3.UnitY * -1f, 100f, out var hit))
{
    System.Console.WriteLine($"Hit body {hit.BodyID.ID} at {hit.Point} (normal {hit.Normal}).");
}

var hits = new List<JoltHit>();
JoltQueries.OverlapSphere(system, new Vector3(0f, 0.5f, 0f), 1f, hits);

// Build a shape from parameters.
var def = new JoltShapeDef
{
    kind = JoltShapeKind.Capsule,
    halfHeight = 1f,
    radius = 0.5f,
};
var settings = def.Build(Vector3.One);
var shape = settings.Create();
settings.Dispose();
```