# HereticalSolutions.ProceduralEnums.Interfaces

Engine-independent contracts for Heretical Framework procedural enums: immutable
CRTP enum members, the registries that own them, a zero-allocation flag set, the
declaration attribute for assembly-scan building, and the registry factory contract.

## Package

- Package ID: `HereticalSolutions.ProceduralEnums.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- License: MIT
- Dependencies: none beyond the BCL

| Type | Role |
|---|---|
| `IProcEnum<TValue, TEnum>` | One immutable member: `Index`, `Value`, owning `Registry`; reference equality via `IEquatable<TEnum>`. |
| `IProcEnumRegistry<TValue, TEnum>` | The immutable owner of up to 64 members: index/value lookup, `TryGetByIndex`/`TryGetByValue`, the `None`/`All` flag sets. |
| `ProcEnumFlags<TValue, TEnum>` | A `readonly struct` flag set over the registry's `ulong` mask: `Has`/`With`/`Without`, `\|`, `&`, `^`, `~`, and registry-scoped equality. |
| `AProcEnumAttribute` | The base attribute marking a `const` field as a member declaration (explicit `Order`, optional `Name`). |
| `Factories.IProcEnumFactory` | Builds registries: `BuildFromAttributes` (assembly scan, string values) and `Build` (explicit `(value, order)` pairs). |

This package holds the contract surface only. The implementation package is
`HereticalSolutions.ProceduralEnums` in the sibling `modules/ProceduralEnums`
module and references this contract package.

## Verification

The contract package is built and its closure exercised by the
`HereticalSolutions.ProceduralEnums` module's verification step, which packs the
package from this module folder. The package is also inspected independently by
the coordinated release preflight.

See the [module dossier](../../docs/migration/modules/procedural-enums.md).