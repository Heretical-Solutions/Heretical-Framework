# HereticalSolutions.Physics.Jolt.Interfaces

Engine-independent contracts for the Heretical Framework Jolt physics backend.

## Package

- Package ID: `HereticalSolutions.Physics.Jolt.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Logging.Interfaces` (first-party contracts; `ILogger` on the engine lifecycle contract)
- License: MIT

Contains the Jolt physics contract surface: the engine lifecycle contract (`IJoltPhysicsEngine` —
initialize/shutdown/update, gravity), the rigid body contract (`IJoltRigidBody` — creation with
motion type and layer, world membership, transform and velocity access, forces/impulses/torques,
activation), the collision shape contract (`IJoltCollisionShape`), the physics enums (`JoltMotionType`,
`JoltActivationMode`, `JoltMotionQuality`, `JoltShapeType`), and the layer configuration with its
collision matrix (`JoltLayerConfiguration`, `JoltLayerEntry`). It does not contain the Jolt
implementation, the JoltPhysicsSharp interop, the Unity integration, `.meta` files, or asmdefs.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Physics.Jolt;

// `engine` comes from the Jolt physics implementation package.
engine.Initialize();
engine.SetGravity(new Vector3(0f, -9.81f, 0f));

IJoltCollisionShape shape = /* box shape from the implementation */;
IJoltRigidBody body = /* rigid body from the implementation */;
body.Create(engine, shape, Vector3.Zero, Quaternion.Identity,
    JoltMotionType.Dynamic, objectLayer: 1, isSensor: false);
body.AddToWorld();
engine.Update(1f / 60f);
```

## Scope

This package is the contracts boundary of the Physics.Jolt family (D-026/D-027, D-101): the source
contracts folder is imported as its own top-level module. The source namespace
`HereticalSolutions.Physics.Jolt` carries no generation suffix, so no rename was applied; original
identifiers remain only in `sourcePath`/provenance (see the dossier). The `Physics.Jolt.Primitives`
package (which depends on the third-party JoltPhysicsSharp interop) and the `Physics.Jolt.Unity`
integration are separate later migration candidates, as is the newer standalone Jolt wrapper in the
Unity 7 alpha project. There is no DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Physics.Jolt.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (this package plus
`HereticalSolutions.Logging.Interfaces`).

See the [module dossier](../../docs/migration/modules/physics-jolt-interfaces.md).