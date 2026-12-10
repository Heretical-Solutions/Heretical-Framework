# HereticalSolutions.Synchronization.DI

Optional dependency-injection binder for Heretical Framework Synchronization timer, time-updater and timer-manager factories.

## Package

- Package ID: `HereticalSolutions.Synchronization.DI`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Dependencies: `HereticalSolutions.Synchronization.Time.Timers`, `HereticalSolutions.Synchronization.Time`, `HereticalSolutions.Synchronization.Time.TimerManagers`, `HereticalSolutions.Delegates.Interfaces`, `HereticalSolutions.Delegates.DI`, `HereticalSolutions.ObjectPools.Interfaces`, `HereticalSolutions.ObjectPools.DI`, `HereticalSolutions.DI.Interfaces`
- License: MIT

This package holds the optional dependency-injection binder only. It was promoted out of
`modules/Synchronization` into its own module folder `modules/Synchronization.DI` in the Phase 0b
dependency-injection module-boundary promotion, following the D-061/D-101 precedent
(`modules/Repositories.Interfaces`, `modules/Interfaces`). The implementation and
contract packages remain in their own modules and are referenced by this binder.

## Verification

The binder package is built and its closure exercised by the `HereticalSolutions.Synchronization`
module's verification step, which still packs the package from this module folder. The
package is also inspected independently by the coordinated release preflight.

See the [promotion dossier](../../docs/migration/modules/di-module-promotion.md).
