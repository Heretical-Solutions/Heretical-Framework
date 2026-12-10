# HereticalSolutions.Metadata

Engine-independent type-keyed and string-keyed metadata contracts, implementations, builders, views, and pooling.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.Metadata.Interfaces` | Read-only/mutable metadata, arbitrary-key, slot, pool, lease, and binding contracts | None |
| `HereticalSolutions.Metadata` | Type/string keyed containers, concurrent type-keyed container, builder, slots, read-only view, and metadata pool | Metadata.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.Metadata;

var metadata = new TypeKeyedMetadata();
metadata.Set<IMetadataSlot<int>>(new MetadataSlot<int>(42));
var slot = metadata.Get<IMetadataSlot<int>>();

using var lease = new MetadataPool(capacity: 2).Rent();
lease.Set<IMetadataSlot<int>>(new MetadataSlot<int>(7));
```

`MetadataBuilder` pre-populates typed slots. `ReadOnlyMetadataView` exposes only reads. Disposing a `MetadataPool` lease clears and returns its container.

## Scope and migration

Source `MetadataV2` maps to unversioned target `Metadata` and `HereticalSolutions.Metadata`. V1 metadata interfaces/implementations and the two adapters that depend on them are excluded. ObjectPools will migrate to the accepted Metadata contracts when it is imported rather than carrying those V1 contracts into the product. Unity integration is a separate future scope.

## Verification

```sh
eng/verify-metadata.sh
```

Builds both packages, runs the 25 applicable source tests, inspects package/provenance, and validates interface-only and pooled-metadata consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/metadata.md) and [verification evidence](../../docs/migration/modules/metadata-verification.md).
