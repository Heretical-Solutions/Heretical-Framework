# HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces

Engine-independent contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- License: MIT

This package holds the `HereticalSolutions.Synchronization.Time.TimerManagers.Interfaces` contract surface only. It was promoted out of
`modules/Synchronization` into its own module folder `modules/Synchronization.Time.TimerManagers.Interfaces` in the Phase 0a
interfaces module-boundary promotion, following the D-061 precedent
(`modules/Repositories.Interfaces`) and the D-074 precedent
(`modules/Persistence.Interfaces`). The implementation package(s) remain in the
`HereticalSolutions.Synchronization` module and reference this contract package.

## Verification

The contract package is built and its closure exercised by the
`HereticalSolutions.Synchronization` module's verification step, which still packs the
package from this module folder. The package is also inspected independently by
the coordinated release preflight.

See the [promotion dossier](../../docs/migration/modules/interfaces-module-promotion.md).
