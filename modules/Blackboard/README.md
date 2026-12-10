# HereticalSolutions.Blackboard

Engine-independent typed blackboard contracts and implementation.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.Blackboard.Interfaces` | Read/write/scope, key/value, change, comparison, and exception contracts | None |
| `HereticalSolutions.Blackboard` | Flat/scoped/concurrent blackboards, comparer registry, key factory, snapshot/delta sync | Blackboard.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.Blackboard;

var health = new BlackboardKey<int>("health");
var board = new Blackboard();
board.Set(health, 100);

var child = board.CreateChild();
child.Set(health, 50);
child.Remove(health); // Re-exposes the parent's value.

bool changed = child.Compare(health, 100, ComparisonOp.Equals);
```

`ConcurrentBlackboard` emits notifications outside its lock. Snapshots/deltas operate on local entries only; scoped parent entries are not captured.

## Scope and migration

Source `BlackboardV2` maps to unversioned target `Blackboard` and `HereticalSolutions.Blackboard`. V1 Blackboard code and the Unity layer are excluded. The source has no V1 adapter in the core. No Persistence or Logging dependency is introduced by this core; serialization adapters are future integration work.

## Verification

```sh
eng/verify-blackboard.sh
```

Builds both packages, runs 30 source tests plus focused concurrency/snapshot regressions, inspects package/provenance, and validates interface-only and scoped blackboard consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/blackboard.md) and [verification evidence](../../docs/migration/modules/blackboard-verification.md).
