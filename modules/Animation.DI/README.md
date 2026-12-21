# HereticalSolutions.Animation.DI

Optional dependency-injection binder for the Heretical Framework Animation module.

## Package

- Package ID: `HereticalSolutions.Animation.DI`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Dependencies: `HereticalSolutions.Animation`, `HereticalSolutions.Animation.Interfaces`,
  `HereticalSolutions.DI.Interfaces`
- License: MIT

This package holds the optional dependency-injection binder only: `AnimationBinder`
registers `AnimationClipLibrary` as the `IAnimationClipLibrary` singleton and
`AnimationSerializer` as the `IAnimationSerializer` singleton (binder priority 15,
module `"Animation"`, both bind targets preserved exactly from the source). The
implementation and contract packages remain in their own modules and are referenced by
this binder. The binder lands in its own module folder following the established
dependency-injection module boundary (the `Splines.DI`, `IK.DI`, `Bags.DI` precedent);
the source binder's DI-contracts using is retargeted to the accepted
`HereticalSolutions.DI` namespace (the exact retarget is recorded in the module
dossier).

## Verification

The binder package is built, packed, and inspected independently, and its first-party
closure is exercised through the `HereticalSolutions.Animation` module's verification.
Consumer-closure verification for the full tree is deferred with the core module: the
feed-free local consumer restore cannot resolve the YamlDotNet dependency the core
carries (the Persistence.YAML/Audio.Core precedent); the exact closure spec is recorded
in the module dossier.

See the [module dossier](../../docs/migration/modules/animation.md).