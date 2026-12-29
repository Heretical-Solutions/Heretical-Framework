# HereticalSolutions.Physics.Jolt

Engine-independent Jolt Physics backend for the Heretical Framework: the non-Unity counterpart
of `Physics.Jolt.Unity`. It composes the landed `Physics.Jolt.Primitives` engine lifecycle and
the `Physics.Jolt.Queries` narrow-phase query surface into a plain .NET physics world with
rigid bodies, constraints (joints), and an explicit Step/Update simulation loop.

## Package

- Package ID: `HereticalSolutions.Physics.Jolt`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Physics.Jolt.Interfaces`,
  `HereticalSolutions.Physics.Jolt.Primitives`, `HereticalSolutions.Physics.Jolt.Queries`
  (first-party), `HereticalSolutions.Logging.Interfaces` (transitive via Primitives), and
  `JoltPhysicsSharp` `[2.30.0]` (third-party, MIT; pulls the transitive native package
  `JoltPhysics.Native` `1.4.0`, which carries the `libjoltc`/`joltc` runtimes assets per RID)
- License: MIT (first-party code); the third-party Jolt bindings and native engine remain
  under their own MIT licenses, recorded in the product notices

Contains the Jolt backend composition surface: `JoltWorld` (the running simulation — world
creation over the Primitives engine lifecycle, rigid-body creation with mass override,
constraint registration, raycast/overlap queries delegated to `JoltQueries`, and the explicit
`Step`/`Update` loop) and `JoltConstraints` (two-body constraint creation — point, fixed,
distance, hinge, slider, cone, swing-twist, six-DOF, and gear — over the JoltPhysicsSharp
constraint settings). It does not contain the JoltPhysicsSharp interop assemblies, the native
`libjoltc` binaries, the Unity integration, `.meta` files, or asmdefs; the native library
arrives only as the declared packages' resolved `runtimes` assets.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Physics.Jolt;

var layers = new JoltLayerConfiguration();
layers.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 0 });
layers.CollisionMatrix[0] = 1;

using var world = new JoltWorld(layers, new Vector3(0f, -9.81f, 0f));

var ground = new JoltBoxShape(new Vector3(5f, 0.5f, 5f));
world.CreateBody(ground, new Vector3(0f, -0.5f, 0f), Quaternion.Identity, JoltMotionType.Static);

var ball = new JoltSphereShape(0.5f);
var dynamic = world.CreateBody(ball, Vector3.UnitY * 10f, Quaternion.Identity, JoltMotionType.Dynamic, mass: 2f);

for (var i = 0; i < 120; i++)
    world.Step(1f / 60f);

if (world.Raycast(Vector3.UnitY * 20f, Vector3.UnitY * -1f, 40f, out var hit))
{
    // hit.BodyID / hit.Point / hit.Fraction
}
```

`JoltWorld`'s constructor and every simulation/query call load the native `joltc` library
through `JoltPhysicsSharp`; the authored tests run the real simulation headless on linux-x64
against the package-resolved `JoltPhysics.Native` 1.4.0 runtime.

## Scope

This package is the backend boundary of the Physics.Jolt family: the engine-independent
counterpart of the Unity-facing `Physics.Jolt.Unity` composition (MonoBehaviour scene host,
body/collider components, MonoBehaviour joints, character controller, gizmos, and Editor
tooling — all Unity-coupled and excluded here). The backend implements the
`Physics.Jolt.Interfaces` contracts over `JoltPhysicsSharp` with no Unity dependency: a plain
.NET physics world driven by an explicit `Step`/`Update` call. There is no DI binder in the
source (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Physics.Jolt
```

Builds the package on `net10.0`, runs the authored headless physics tests (real Jolt
simulation on linux-x64), and inspects package/provenance. The clean-consumer case is deferred
like Physics.Jolt.Primitives': the exact closure includes the third-party
`JoltPhysicsSharp`/`JoltPhysics.Native` packages, which are not supplied by the local package
feed, so consumer verification runs through the publish pipeline and a manual clean consumer.

See the [module dossier](../../docs/migration/modules/physics-jolt.md).