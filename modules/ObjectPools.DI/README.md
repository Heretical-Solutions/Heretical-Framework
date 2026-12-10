# HereticalSolutions.ObjectPools.DI

Optional dependency-injection binder for Heretical Framework ObjectPools factories.

## Package

- Package ID: `HereticalSolutions.ObjectPools.DI`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Dependencies: `HereticalSolutions.ObjectPools`, `HereticalSolutions.ObjectPools.Interfaces`, `HereticalSolutions.DI.Interfaces`
- License: MIT

This package holds the optional dependency-injection binder only. It was promoted out of
`modules/ObjectPools` into its own module folder `modules/ObjectPools.DI` in the Phase 0b
dependency-injection module-boundary promotion, following the D-061/D-101 precedent
(`modules/Repositories.Interfaces`, `modules/Interfaces`). The implementation and
contract packages remain in their own modules and are referenced by this binder.

## Verification

The binder package is built and its closure exercised by the `HereticalSolutions.ObjectPools`
module's verification step, which still packs the package from this module folder. The
package is also inspected independently by the coordinated release preflight.

See the [promotion dossier](../../docs/migration/modules/di-module-promotion.md).
