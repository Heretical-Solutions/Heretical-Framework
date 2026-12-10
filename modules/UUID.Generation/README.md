# HereticalSolutions.UUID.Generation

Engine-independent UUID allocation contracts, controllers, and factories.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.UUID.Generation.Interfaces` | `IUUIDAllocationController<TUUID>` | None |
| `HereticalSolutions.UUID.Generation` | GUID/byte/ushort controllers and `UUIDAllocationFactory` | UUID.Generation.Interfaces and Logging.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. Logging.Interfaces is used for exhaustion reporting and logger resolution. Logging core is also required for the factory's `TryFormatException` convenience extension. Byte/ushort exhaustion is null-logger safe and returns `INVALID_VALUE`.

## Example

```csharp
using HereticalSolutions.UUID.Generation.Factories;

var factory = new UUIDAllocationFactory(loggerResolver);
var controller = factory.BuildGUIDAllocationController();

if (controller.AllocateUUID(out var id))
{
    // Use the allocated GUID.
    controller.FreeUUID(id);
}
```

## Scope

Repository-based UUID mapping is a separate future module and is excluded. No `.meta`, asmdef, Unity, or `Core` source is included. No DI binder is added for this factory.

## Verification

```sh
eng/verify-uuid-generation.sh
```

Builds both packages, runs allocation/exhaustion/factory tests, inspects package/provenance, and validates interface-only and implementation consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/uuid-generation.md) and [verification evidence](../../docs/migration/modules/uuid-generation-verification.md).
