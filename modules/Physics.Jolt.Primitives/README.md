# HereticalSolutions.Physics.Jolt.Primitives

Engine-independent Jolt Physics primitives for the Heretical Framework: the physics engine
lifecycle, collision-shape wrappers, rigid-body wrapper, and query extensions implemented over
the official `JoltPhysicsSharp` bindings.

## Package

- Package ID: `HereticalSolutions.Physics.Jolt.Primitives`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Physics.Jolt.Interfaces` and
  `HereticalSolutions.Logging.Interfaces` (first-party contracts), `JoltPhysicsSharp`
  `[2.26.0]` (third-party, MIT; pulls the transitive native package `JoltPhysics.Native`
  `1.3.0`, which carries the `libjoltc`/`joltc` runtimes assets per RID)
- License: MIT (first-party code); the third-party Jolt bindings and native engine remain
  under their own MIT licenses, recorded in the product notices

Contains the Jolt implementation surface of the source `Physics.Jolt.Primitives` folder:
`JoltPhysicsEngine` (Foundation/JobSystem/PhysicsSystem lifecycle, layer configuration,
fixed/manual stepping, gravity), the collision-shape wrappers `JoltBoxShape`, `JoltSphereShape`,
`JoltCapsuleShape`, `JoltCylinderShape`, `JoltMeshShape`, and `JoltCompoundShape`, the rigid-body
wrapper `JoltRigidBody`, and the query extensions `JoltPhysicsExtensions.Raycast`,
`OverlapBox`, and `OverlapSphere` with their `JoltRaycastHit` result. It does not contain the
JoltPhysicsSharp interop assemblies, the native `libjoltc` binaries, the Unity integration,
`.meta` files, or asmdefs; the native library arrives only as the declared packages' resolved
`runtimes` assets.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Physics.Jolt;

var engine = new JoltPhysicsEngine();
engine.Initialize();

var layers = new JoltLayerConfiguration();
layers.Layers.Add(new JoltLayerEntry { Name = "Default", ObjectLayerIndex = 0, BroadPhaseLayerIndex = 0 });
layers.Layers.Add(new JoltLayerEntry { Name = "Other", ObjectLayerIndex = 1, BroadPhaseLayerIndex = 1 });
layers.CollisionMatrix[0] = 0b11; // bitmask: layer 0 collides with layers 0 and 1
layers.CollisionMatrix[1] = 0b11;
engine.SetLayerConfiguration(layers);

engine.StartSimulation();

var shape = new JoltBoxShape(new Vector3(0.5f, 0.5f, 0.5f));
var body = new JoltRigidBody();
body.Create(engine, shape, Vector3.UnitY * 10f, Quaternion.Identity,
    JoltMotionType.Dynamic, objectLayer: 0);
body.AddToWorld();

engine.Update(1f / 60f);

if (engine.Raycast(Vector3.UnitY * 20f, Vector3.UnitY * -1f, 40f, out var hit))
{
    // hit.BodyID / hit.Position / hit.Fraction
}

engine.Shutdown();
```

`JoltPhysicsEngine.Initialize` and every simulation/query call load the native `joltc`
library through `JoltPhysicsSharp`; the authored tests cover compilation and the guard paths
only, so real simulation requires a platform whose RID ships a `JoltPhysics.Native` runtime
asset (linux-x64, linux-arm64, osx, win-x64, win-arm64, android).

## Scope

This package is the primitives boundary of the Physics.Jolt family (D-026/D-027): the source
primitives folder is imported as its own top-level module on top of the already-landed
`Physics.Jolt.Interfaces` contracts. The source namespace `HereticalSolutions.Physics.Jolt`
carries no generation suffix, so no rename was applied; original identifiers remain only in
`sourcePath`/provenance (see the dossier). The Unity-facing composition surface
(`Physics.Jolt.Unity`) and the newer standalone Jolt wrapper in the Unity 7 alpha project
(D-106) are separate later migration candidates. There is no DI binder in the source
primitives (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Physics.Jolt.Primitives
```

Builds the package on `net10.0`, runs the authored guard/contract tests (native-free by
design), inspects package/provenance, and verifies the import hashes against the pinned
source revision. The clean-consumer case is deferred like DearImGui's: the exact closure
includes the third-party `JoltPhysicsSharp`/`JoltPhysics.Native` packages, which are not
supplied by the local package feed, so consumer verification runs through the publish
pipeline and a manual clean consumer (see the dossier).

See the [module dossier](../../docs/migration/modules/physics-jolt-primitives.md).