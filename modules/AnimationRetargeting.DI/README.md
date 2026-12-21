# HereticalSolutions.AnimationRetargeting.DI

Optional dependency-injection binder for the Heretical Framework Animation retargeting
module.

## Package

- Package ID: `HereticalSolutions.AnimationRetargeting.DI`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Dependencies: `HereticalSolutions.AnimationRetargeting.Interfaces`,
  `HereticalSolutions.AnimationRetargeting`, `HereticalSolutions.Animation.DI`,
  `HereticalSolutions.IK.DI`, `HereticalSolutions.IK.Interfaces`,
  `HereticalSolutions.DI.Interfaces`
- License: MIT

This package holds the optional dependency-injection binder only: `AnimationRetargetingBinder`
registers `SkeletonFactory` as the `ISkeletonFactory` singleton and `BoneMapper` as the
`IBoneMapper` singleton, and registers `ILocatorResolver` and `IPassPipeline` as factories —
each resolution builds a fresh pose-driven locator resolver or a fresh pass pipeline around a
fresh `PassContext` whose IK solver factory comes from the IK binder (binder priority 20,
module `"AnimationRetargeting"`, all four bind targets preserved exactly from the source).
The implementation and contract packages remain in their own modules and are referenced by
this binder. The binder lands in its own module folder following the established
dependency-injection module boundary (the `Splines.DI`, `IK.DI`, `Animation.DI`, `Bags.DI`
precedent); the core retargeting package carries zero DI dependency.

## Verification

The binder package is built, packed, and inspected independently, and its first-party
closure is exercised through the `HereticalSolutions.AnimationRetargeting` module's
verification. Consumer-closure verification for the full tree is deferred with the core
module: the feed-free local consumer restore cannot resolve the YamlDotNet dependency the
core carries (the Persistence.YAML/Audio.Core precedent); the exact closure spec is recorded
in the module dossier.

See the [module dossier](../../docs/migration/modules/animation-retargeting.md).