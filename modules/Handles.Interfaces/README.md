# HereticalSolutions.Handles.Interfaces

Engine-independent handle contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Handles.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT

Contains the shared `IHandle` contract — the generation-stamped handle surface
(`IsValid`, `Generation`) that resource handles and entity references
implement. A handle pairs a slot identity with a generation counter that
changes whenever the slot is recycled, so a handle issued before the recycle
can be rejected instead of aliasing the new occupant (ABA-safe). Validity
semantics are implementation-defined: a standalone resource handle treats
generation 0 as "never issued", while an entity reference derives validity
from its slot id.

No registry contract is authored: no consumer needs the registry abstraction,
so the implementation module ships `HandleRegistry<T>` as a plain sealed
class.

## Verification

The contracts package has no test project of its own; it is built, packed, and
consumed through the implementation module:

```sh
python3 eng/verify-module.py modules/Handles
```