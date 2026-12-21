# HereticalSolutions.Physics.Bepu

Engine-independent Bepu physics simulation surface for the Heretical
Framework: the simulation-configuration callbacks the alpha Bepu wrapper
hands to `BepuPhysics.Simulation.Create` - the specialized narrow-phase
pair-response callbacks and the gravity/damping pose-integrator callbacks,
sharing the per-collidable contact material contract from
`HereticalSolutions.Physics.Bepu.Interfaces` - over the BepuPhysics
2.5.0-beta.33 NuGet packages (owner-approved beta pin, 2026-12-17).

## Package

- Package ID: `HereticalSolutions.Physics.Bepu`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: the first-party `HereticalSolutions.Physics.Bepu.Interfaces`
  contracts package (`0.1.0-alpha.1`; the `BepuMaterial` contact material
  contract) and the exact-pinned third-party `BepuPhysics`
  `[2.5.0-beta.33]` and `BepuUtilities` `[2.5.0-beta.33]` (Apache-2.0;
  pure managed `net8.0` assemblies consumable from `net10.0`; BepuPhysics
  depends on BepuUtilities exactly, so the third-party closure is exactly
  the two packages; no natives, no `runtimes/` assets)
- License: MIT (first-party code); third-party Apache-2.0 text at
  `licenses/BepuPhysics2-LICENSE.txt`

Contains the two engine-independent callback types extracted (adapted) from
the Unity-first alpha wrapper's `Assets/Bepu/Runtime/BepuWorld.cs` at pin
`91223f4`: `BepuNarrowPhaseCallbacks` (`INarrowPhaseCallbacks`:
mobility-based contact-generation filtering, pair friction as the geometric
mean, contact-spring bounce expressed through `PairMaterialProperties` -
Bepu has no coefficient of restitution - and sensor-pair skipping via the
static sensor handle sets), and `BepuPoseIntegratorCallbacks`
(`IPoseIntegratorCallbacks`: per-body gravity-scale gathering over SIMD
bundles plus linear/angular velocity damping). The third extracted type,
`BepuMaterial` (the friction / bounciness / gravity-scale pair material
model), now lives in the contracts package
`HereticalSolutions.Physics.Bepu.Interfaces` (owner-approved 2026-12-18);
this package references it, and both packages share the source namespace
`Heretical.Bepu`.

The source namespace `Heretical.Bepu` is preserved verbatim, so the deferred
Unity/UPM adapter of this family resolves these types through
enclosing-namespace lookup without `using` directives. Adaptations are
minimal and recorded in `migration.json`: the single Unity call
`Mathf.Clamp01` became the BCL `Math.Clamp(x, 0f, 1f)`, and the integrator's
`Gravity` field is `System.Numerics.Vector3` instead of `UnityEngine.Vector3`
(the `ToBepu()` conversion it fed became redundant).

## Example

```csharp
using System.Numerics;
using BepuPhysics;
using BepuUtilities.Memory;
using Heretical.Bepu;

var pool = new BufferPool();
var materials = new CollidableProperty<BepuMaterial>(pool);
var simulation = Simulation.Create(
    pool,
    new BepuNarrowPhaseCallbacks(materials),
    new BepuPoseIntegratorCallbacks(
        new Vector3(0f, -9.81f, 0f), 0.02f, 0.05f, materials),
    new SolveDescription(8, 1));
// Add bodies/statics, set materials[handle], then step:
// simulation.Timestep(1f / 60f, dispatcher);
```

## Scope

This package is the engine-independent simulation-configuration surface of
the Bepu family. It does not contain the MonoBehaviour world/body binding
(`BepuWorld`, `BepuBody`), the Unity-type-coupled query, shape-definition,
joint, character-controller, or sensor-reporter surface, `BepuMath` (every
method converts to/from `UnityEngine` types), the `InputSystem` test
harnesses, the `UnityEditor` tooling, or any Unity payload (`.asmdef`,
`.meta`) - those are deferred UPM candidates recorded in the module dossier.
The vendored BepuPhysics source tree at the alpha pin is not imported; the
maintained NuGet packages are the dependency (owner gate 2, 2026-12-17).
The contracts boundary `HereticalSolutions.Physics.Bepu.Interfaces`
(owner-approved 2026-12-18) carries the separable `BepuMaterial` contact
material contract; the two callback structs stay implementation-only because
they implement the third-party `INarrowPhaseCallbacks` /
`IPoseIntegratorCallbacks` interfaces and expose `BepuPhysics`/`BepuUtilities`
types in their public surface (recorded in the contracts dossier). There is
no DI binder (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Physics.Bepu
```

Builds the package on `net10.0`, runs the authored deterministic test suite
(33 tests against the real BepuPhysics engine: material shape, mobility
filtering, pair-material computation including both clamp arms, sensor
skipping, integrator flags, SIMD-bundle gravity/damping math, and
single-threaded end-to-end simulation behavior), inspects
package/provenance, and verifies the import hashes against the pinned
source revision.

**Known gap:** multithreaded dispatcher behavior is not covered (the suite
runs single-threaded `Timestep(dt, null)` for determinism); the alpha
wrapper's IL2CPP/AOT behavior is unproven and recorded as a gap in the
dossier rather than fabricated as a test.

See the [module dossier](../../docs/migration/modules/physics-bepu.md).