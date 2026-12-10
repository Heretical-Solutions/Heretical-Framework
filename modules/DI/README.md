# HereticalSolutions.DI

Engine-independent dependency-injection contracts and deterministic binder bootstrap for Heretical Framework.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.DI.Interfaces` | Container, registration/resolution, binder/module, capability, scope, plan, activation, source, settings, and exception contracts | None |
| `HereticalSolutions.DI` | `BinderRegistry`, deterministic Kahn ordering, explicit sources, activators, and internal binder/module planning | DI.Interfaces |

Both packages are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. They contain no Autofac, Microsoft.Extensions.DependencyInjection, Zenject, Unity, Logging implementation, `.meta`, or asmdef references.

## Naming

Source `DIV2` maps to target `DI`; source `HereticalSolutions.DI.V2` maps to `HereticalSolutions.DI`. `DIV2Exception` becomes `DIException`. Original source paths and hashes remain in `migration.json` alongside transformed target hashes.

## Example

```csharp
using HereticalSolutions.DI;

var source = new ListBinderSource()
    .AddBinder<CoreBinder>()
    .AddBinder<ServiceBinder>();

var plan = new BinderRegistry(source).Plan();
```

The registry honors declared binder/module dependencies, priority ordering, explicit sources, and bind-target validation. Container implementations belong to separate adapter packages and are not included in this module.

## Verification

```sh
eng/verify-di.sh
```

Builds both packages, runs the 22 container-independent source tests, inspects package/provenance data, and validates interface-only and deterministic-plan consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/di.md) and [verification evidence](../../docs/migration/modules/di-verification.md).
