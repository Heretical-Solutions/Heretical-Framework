# HereticalSolutions.BidirectionalMaps

Engine-independent dictionary-backed bidirectional maps, concurrent/async adapters, and DI binding.

## Packages

| Package | Contents | First-party dependencies |
|---|---|---|
| `HereticalSolutions.BidirectionalMaps.Interfaces` | Read-only/mutable maps and factory contracts | LifetimeManagement.Interfaces |
| `HereticalSolutions.BidirectionalMaps` | Dictionary map and factory | BidirectionalMaps.Interfaces, LifetimeManagement.Interfaces, Stateful.Interfaces, Logging |
| `HereticalSolutions.BidirectionalMaps.Concurrent` | Lock-guarded map and factory | BidirectionalMaps, BidirectionalMaps.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.BidirectionalMaps.Async.Interfaces` | Async map and factory contracts | LifetimeManagement.Interfaces |
| `HereticalSolutions.BidirectionalMaps.Async` | In-memory async map and factory | BidirectionalMaps, BidirectionalMaps.Interfaces, BidirectionalMaps.Async.Interfaces, LifetimeManagement.Interfaces |
| `HereticalSolutions.BidirectionalMaps.DI` | BidirectionalMaps binder | BidirectionalMaps, BidirectionalMaps.Interfaces, DI.Interfaces |

All packages are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. Logging is used for optional exception formatting only on throwing paths.

## Example

```csharp
using HereticalSolutions.BidirectionalMaps.Factories;

var factory = new BidirectionalMapFactory(loggerResolver);
IBidirectionalMap<string, int> map = factory.BuildDictionaryBidirectionalMap<string, int>();
map.Add("left", 42);
int right = map.GetRight("left");
string left = map.GetLeft(42);
```

Every mutating operation validates preconditions before changing state. Concurrent guards serialize compound operations under a single per-instance lock. Async adapters honor cancellation and provide snapshot reads. Clones use fresh backing stores and preserve comparers without cloning contained values.

## Scope and migration

Source `Bidirectional mapsV2` maps to unversioned target `BidirectionalMaps` and `HereticalSolutions.BidirectionalMaps[.Async|.Concurrent|.DI]`. Legacy repository one-to-one maps are excluded. Source `.Interfaces` and implementation packages remain separate, including Async.Interfaces and Async.

## Verification

```sh
eng/verify-bidirectional-maps.sh
```

Builds all six packages, runs all 55 source tests plus a binder regression, inspects package/provenance, and validates every interface/implementation consumer with exact dependency closures.

See the [module dossier](../../docs/migration/modules/bidirectional-maps.md) and [verification evidence](../../docs/migration/modules/bidirectional-maps-verification.md).
