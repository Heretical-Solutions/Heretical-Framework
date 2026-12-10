# HereticalSolutions.MVVM

Engine-independent observable properties, commands, view models, and views.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.MVVM.Interfaces` | Observable/command/view-model/view contracts and delegate types | None |
| `HereticalSolutions.MVVM` | Observable properties, relay commands, view-model base, view bases, and property factory | MVVM.Interfaces, LifetimeManagement.Interfaces, Logging |

Both are version `0.1.0-alpha.1`, target `net10.0`, and have no third-party runtime dependencies. Logging is used for duplicate publication errors and missing binding diagnostics.

## Example

```csharp
using HereticalSolutions.MVVM;

var property = new ObservableProperty<int>(1);
property.Subscribe(value => Console.WriteLine(value));
property.Value = 2;

var command = new RelayCommand(() => property.Value = 3);
command.Execute();
```

`AViewModel` publishes string-keyed observables and commands. `BoundView` resolves those properties, replays current values, guards apply behavior during cleanup, and unsubscribes on unbind.

## Scope and migration

Source `MVVMV2` maps to unversioned target `MVVM` and `HereticalSolutions.MVVM`. V1 MVVM and all Unity/UGUI/UIToolkit/localization integration folders are excluded. No DI binder exists in the core; no artificial binder is added.

## Verification

```sh
python3 eng/verify-module.py modules/MVVM
```

Builds both packages, runs all 27 source tests, inspects package/provenance, and validates interface-only and observable/lifecycle consumers with exact dependency closures.

See the [module dossier](../../docs/migration/modules/mvvm.md) and [verification evidence](../../docs/migration/modules/mvvm-verification.md).
