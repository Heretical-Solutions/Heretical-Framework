# HereticalSolutions.Physics.Bepu.Interfaces

Engine-independent contracts for the Heretical Framework Bepu physics backend.

## Package

- Package ID: `HereticalSolutions.Physics.Bepu.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — zero first-party and zero third-party (BCL-only)
- License: MIT

Contains the Bepu physics contract surface: `BepuMaterial`, the per-collidable
contact material model (friction, bounciness, gravity scale) that the
simulation's narrow-phase and pose-integrator callbacks read for every
contacting pair. It does not contain the Bepu implementation, the
`BepuPhysics`/`BepuUtilities` interop, the Unity integration, `.meta` files,
or asmdefs.

The source namespace `Heretical.Bepu` is preserved verbatim, so the deferred
Unity/UPM adapter of this family resolves the contract through
enclosing-namespace lookup without `using` directives.

## Example

```csharp
using Heretical.Bepu;

// The contact material model is carried per collidable by the simulation's
// material property (BepuPhysics' CollidableProperty<BepuMaterial>), which the
// HereticalSolutions.Physics.Bepu implementation package feeds to the
// narrow-phase and pose-integrator callbacks.
var material = new BepuMaterial { Friction = 0.75f, Bounciness = 0.25f, GravityScale = 1.0f };
```

## Scope

This package is the contracts boundary of the Physics.Bepu family (D-026/D-027;
owner-approved 2026-12-18): `BepuMaterial` moved here from the implementation
package, which now references this package. The family's two callback structs
(`BepuNarrowPhaseCallbacks`, `BepuPoseIntegratorCallbacks`) stay
implementation-only: they implement the third-party `INarrowPhaseCallbacks` /
`IPoseIntegratorCallbacks` interfaces and expose `BepuPhysics`/`BepuUtilities`
types (`CollidableProperty<T>`, `Simulation`, the SIMD wide types, …) in their
public surface, so moving them here would force a third-party edge into a
contracts package — rejected as non-minimal, keeping the Jolt-style
zero-dependency boundary (`Physics.Jolt.Interfaces` precedent). The exact
constraint and the rejected alternative are recorded in the module dossier.

The family's Unity-first surface (the `BepuWorld` MonoBehaviour host, body/query/
shape/joint/character bindings, `BepuMath`, test harnesses, editor tooling)
remains a deferred UPM candidate recorded in the `Physics.Bepu` module dossier.
There is no DI binder (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Physics.Bepu.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects
package/provenance, and compiles a contracts-only consumer with the exact
declared closure (this package alone).

See the [module dossier](../../docs/migration/modules/physics-bepu-interfaces.md).