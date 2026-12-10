# HereticalSolutions.TextEnrichers.Interfaces

Engine-independent contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.TextEnrichers.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- License: MIT

This package holds the `HereticalSolutions.TextEnrichers.Interfaces` contract surface only. It was promoted out of
`modules/TextEnrichers` into its own module folder `modules/TextEnrichers.Interfaces` in the Phase 0a
interfaces module-boundary promotion, following the D-061 precedent
(`modules/Repositories.Interfaces`) and the D-074 precedent
(`modules/Persistence.Interfaces`). The implementation package(s) remain in the
`HereticalSolutions.TextEnrichers` module and reference this contract package.

## Verification

The contract package is built and its closure exercised by the
`HereticalSolutions.TextEnrichers` module's verification step, which still packs the
package from this module folder. The package is also inspected independently by
the coordinated release preflight.

See the [promotion dossier](../../docs/migration/modules/interfaces-module-promotion.md).
