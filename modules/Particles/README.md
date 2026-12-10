# Heretical Solutions Particles

Engine-independent particle system for engine-free .NET: an engine-agnostic settings/contract surface (curves, gradients, enums, a particle field/layout schema, and runtime/render interfaces) plus a deterministic CPU implementation (fixed-step emitter runtime, seeded RNG, perlin noise, unmanaged particle pooling, per-module updaters, curve/gradient evaluation, and CPU/mesh render expansion). The implementation uses `System.Numerics` and `System.Runtime.InteropServices` (unmanaged pooling) only; no Unity, DI, logging, native, or third-party runtime dependency is required.

## Packages

- `HereticalSolutions.Particles.Interfaces`: settings DTOs (`ParticleSystemSettings` and its per-module settings), `MinMaxCurve`/`MinMaxGradient`/`FloatCurve`/`Gradient`, the particle enums, the `ParticleField`/`ParticleFields`/`ParticleLayout` schema, and the runtime/render contracts (`IParticleSystemInstance`/`IParticleSystemFactory`/`IParticleSystemStats`/`IParticleBufferView`, render command/buffer/vertex contracts). No first-party dependency.
- `HereticalSolutions.Particles`: the implementation (`ParticleSystemInstance`/`ParticleSystemFactory`, `ParticleEmitterRuntime`, `ParticlePool`, `ParticleBufferView`, `ParticleRng`, `PerlinNoise`, the curve/gradient evaluators, the module updaters, `ShapeSampler`, and the CPU/mesh expanders). It depends on Particles.Interfaces at `0.1.0-alpha.1`.

Both packages target `net10.0`; tests target `net10.0`. The implementation enables `AllowUnsafeBlocks` for its pointer/span access and `Marshal` unmanaged pooling. The packages are independent of the Unity source repository and contain no `.meta` or asmdef files. The source folders are already unversioned, so no generation-suffix rename applies. No DI package is provided because the source has no binder surface: instances are created directly through `IParticleSystemFactory`/`ParticleSystemFactory` and composed by the host.

## Behavior contracts

- A `ParticleSystemSettings` describes one system; `ParticleSystemFactory.Create` validates it and throws `ArgumentException` with a reason when `MaxParticles`, `FixedStepHz`, `Duration`, or `EmitterScale` is invalid.
- Simulation advances on a fixed-step accumulator (`FixedStepHz`) so `Play`, `Simulate`, `Rewind`, and per-tick behavior are deterministic; the seeded `ParticleRng` state is snapshotted for bit-exact re-simulation on the CPU path.
- Disabled modules contribute neither memory (the field layout schema is built from enabled modules) nor CPU.
- `IParticleBufferView` exposes `ReadOnlySpan` views over the live pool block (valid until the next tick); `EmitRenderCommands` writes buffer-upload and draw commands into a caller-supplied sink.
- The optional `ParallelUpdaters` mode runs per-particle updaters over disjoint index partitions via `Parallel.For`; per-particle results are identical regardless of thread count.

## Verification

From the Framework repository root:

```bash
python3 eng/verify-module.py modules/Particles
```

The verifier performs locked restore, both-TFM Release builds, NUnit tests, package/provenance inspection, and isolated interface-only and implementation consumers using only local packages. See `docs/migration/modules/particles-verification.md` for actual results and `docs/migration/modules/particles.md` for the approved migration scope. Unity/UPM, GPU rendering, editor, playmode, benchmark, live CI, publication, and real-feed verification are not included.
