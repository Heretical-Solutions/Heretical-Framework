# HereticalSolutions.DI.Microsoft

Microsoft.Extensions.DependencyInjection backend for the Heretical Framework DI
contracts.

The module lets consumers run the Framework's binder-authored registrations over
Microsoft.Extensions.DependencyInjection instead of another container backend,
without changing binder code: binders keep using `IRegistrationContainer`,
`IBinder`, and `IResolutionContext` from `HereticalSolutions.DI.Interfaces`,
and this module supplies the container implementations over
`ServiceCollection`/`ServiceProvider`.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.DI.Microsoft` | `MicrosoftDiRegistrationContainer`, `MicrosoftDiResolvableContainer`, `ServiceNotRegisteredException` | `HereticalSolutions.DI.Interfaces`; `Microsoft.Extensions.DependencyInjection` (exact-pinned, third-party) |

There is no separate `.Interfaces` package: the module implements the existing
Framework DI contracts.

## Mapping

| Contract verb | Microsoft.Extensions.DependencyInjection |
|---|---|
| `RegisterInstance<T>(instance)` | `AddSingleton<T>(instance)` |
| `RegisterFactory<T>(factory)` | `AddSingleton(typeof(T), sp => factory(adapter(sp)))` — a singleton factory; the adapter implements `IResolutionContext` over the `IServiceProvider` |
| `RegisterSingleton<TInterface, TImplementation>()` | `AddSingleton(typeof(TInterface), typeof(TImplementation))` |
| `RegisterTransient<...>()` | `AddTransient(...)` |
| `RegisterScoped<...>()` | `AddScoped(...)` |
| `RegisterKeyedSingleton<...>(key)` | `AddKeyedSingleton(typeof(TInterface), key, typeof(TImplementation))` |
| `RegisterOpenGenericSingleton(...)` | `AddSingleton(openService, openImplementation)` |
| `RegisterMany<...>()` | additional `AddSingleton` registrations; `ResolveAll`/`ResolveEnumerable` collect them |
| `Build()` | `BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true })` (idempotent) |

`RegisterFactory` delegates receive an `IResolutionContext` that resolves other
registrations lazily at first resolution — including registrations added after
the factory was registered (forward references) and factory chains where each
factory resolves the previous link. Singleton factories are constructed exactly
once per container.

Resolving an unregistered service throws `ServiceNotRegisteredException` (a
`DIException` subclass); `TryResolve` returns `false` for it, including when a
factory delegate fails to resolve a missing dependency. Other factory failures
propagate.

## Backend notes

- Microsoft.Extensions.DependencyInjection 10.x removed the `IsRegistered`
  extension, so registration presence is probed via `GetService`: a registered
  factory that returns `null` is reported as not registered, and the probe
  constructs the service it queries (singleton results are cached).
- `RegisterSingletonWhen` evaluates the predicate once at registration time; a
  `false` predicate skips the registration entirely (emulated).
- `RegisterSingletonAutoActivated` eagerly constructs the registration during
  `Build()` (emulated).
- `CreateChildScope()` on the registration phase returns a view of the parent's
  registrations that rejects further registration; resolution-phase child scopes
  come from `IResolvableContainer.CreateScope()` and dispose their own services.
- `ObjectInjection` and registration `Metadata` are not supported by the
  backend and report `NotSupported` via `SupportLevel`.

## Example

```csharp
var container = new MicrosoftDiRegistrationContainer();

container.RegisterInstance<IConfig>(new Config(42));

container.RegisterFactory<IServiceA>(
    ctx => new ServiceA(ctx.Resolve<IConfig>()));

var resolvable = container.Build();

var service = resolvable.Resolve<IServiceA>();
```

With binders (registry-owned discovery and ordering):

```csharp
var source = new ListBinderSource()
    .AddBinder<MessageBusBinder>();

var resolvable = new BinderRegistry(source)
    .Initialize(new MicrosoftDiRegistrationContainer());
```

## Verification

```bash
dotnet build modules/DI.Microsoft/src/HereticalSolutions.DI.Microsoft/HereticalSolutions.DI.Microsoft.csproj --configuration Release
dotnet test modules/DI.Microsoft/tests/HereticalSolutions.DI.Microsoft.Tests/HereticalSolutions.DI.Microsoft.Tests.csproj
```