# HereticalSolutions.UUID.Mapping

Engine-independent UUID-to-path mapping for Heretical Framework: a UUID registry that resolves
a UUID to its path and a path to its UUID, plus the serializable address descriptor.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.UUID.Mapping.Interfaces` | The `IUUIDRegistry<TUUID>` contract: the has/get/add/modify/remove surface plus the `AllUUIDs`/`AllPaths` enumeration properties. |
| `HereticalSolutions.UUID.Mapping` | The `UUIDRegistry<TUUID>` implementation (a pure delegating wrapper over `IOneToOneMap<string, TUUID>`) and the `[Serializable]` `AddressDescriptor` struct. |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL. `HereticalSolutions.UUID.Mapping.Interfaces` has no
first-party dependencies; `HereticalSolutions.UUID.Mapping` consumes the contracts package and the
`HereticalSolutions.Repositories.Interfaces` one-to-one-map contract. There is no DI binder and no
factory: the source family declares neither, so the module is binder-less (D-017).

## Example

```csharp
using System;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.UUID.Mapping;

var map = new OneToOneMapFactory(null).BuildDictionaryOneToOneMap<string, Guid>();
var registry = new UUIDRegistry<Guid>(map);

var uuid = Guid.NewGuid();

registry.TryAdd("/assets/hero.prefab", uuid);

if (registry.TryGetUUIDByPath("/assets/hero.prefab", out var resolved))
{
    // resolved == uuid
}
```

## Scope

The contracts package keeps the base `HereticalSolutions.UUID.Mapping` namespace, matching the
module convention where a split package keeps its namespace root. `UUID.Mapping` is a separate
module from `UUID.Generation`; it does not import UUID-allocation code and `UUID.Generation` does
not import mapping code.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/UUID.Mapping
```

Builds both target frameworks, runs the authored tests, inspects package/provenance, and compiles
consumers with the exact declared closures.

See the [module dossier](../../docs/migration/modules/uuid-mapping.md) and
[verification evidence](../../docs/migration/modules/uuid-mapping-verification.md).
