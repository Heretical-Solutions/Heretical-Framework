# HereticalSolutions.Random

Engine-independent random-generation contracts and `System.Random` implementation.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.Random.Interfaces` | `IRandomGenerator` | None |
| `HereticalSolutions.Random` | `SystemRandomGenerator` and `RandomFactory` | Random.Interfaces |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies.

## Example

```csharp
using HereticalSolutions.RandomGeneration.Factories;

var generator = RandomFactory.BuildSystemRandomGenerator();
float value = generator.Random(0f, 1f);
```

The implementation seeds from a GUID and is intentionally nondeterministic. No deterministic seed API is introduced during migration.

## Scope

Unrelated helpers and UUID generation are excluded. No `.meta`, asmdef, Unity, or `Core` source is included. No DI binder is added for the static factory.

## Verification

```sh
eng/verify-random.sh
```

Builds both packages, runs range/factory tests, inspects package/provenance, and validates interface-only and implementation consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/random.md) and [verification evidence](../../docs/migration/modules/random-verification.md).
