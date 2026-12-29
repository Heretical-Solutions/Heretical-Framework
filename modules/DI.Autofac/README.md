# HereticalSolutions.DI.Autofac

Autofac backend for the Heretical Framework DI contracts.

The module lets consumers run the Framework's binder-authored registrations over
Autofac instead of another container backend, without changing binder code:
binders keep using `IRegistrationContainer`, `IBinder`, and `IResolutionContext`
from `HereticalSolutions.DI.Interfaces`, and this module supplies the container
implementations over `ContainerBuilder`/`IContainer`/`ILifetimeScope`.

## Packages

| Package | Contents | Dependencies |
|---|---|---|
| `HereticalSolutions.DI.Autofac` | `AutofacRegistrationContainer`, `AutofacResolvableContainer` | `HereticalSolutions.DI.Interfaces`; `Autofac` (exact-pinned, third-party) |

There is no separate `.Interfaces` package: the module implements the existing
Framework DI contracts.

## Mapping

| Contract verb | Autofac |
|---|---|
| `RegisterInstance<T>(instance)` | `RegisterInstance(instance).As<T>().SingleInstance()` |
| `RegisterFactory<T>(factory)` | `Register(c => factory(adapter(c))).As<T>().SingleInstance()` — a singleton factory; the adapter implements `IResolutionContext` over the `IComponentContext` |
| `RegisterSingleton<TInterface, TImplementation>()` | `RegisterType<TImplementation>().As<TInterface>().SingleInstance()` |
| `RegisterTransient<...>()` | `RegisterType<TImplementation>().As<TInterface>().InstancePerDependency()` |
| `RegisterScoped<...>()` | `RegisterType<TImplementation>().As<TInterface>().InstancePerLifetimeScope()` |
| `RegisterKeyedSingleton<...>(key)` | `RegisterType<TImplementation>().Named<TInterface>(key.ToString()).SingleInstance()` |
| `RegisterOpenGenericSingleton(...)` | `RegisterGeneric(openImplementation).As(openService).SingleInstance()` |
| `RegisterMany<...>()` | additional `RegisterType` registrations; `ResolveAll`/`ResolveEnumerable` collect them via `IEnumerable<T>` |
| `Build()` | `ContainerBuilder.Build()` (idempotent); auto-activated registrations are constructed here |

`RegisterFactory` delegates receive an `IResolutionContext` that resolves other
registrations lazily at first resolution — including registrations added after
the factory was registered (forward references) and factory chains where each
factory resolves the previous link. Singleton factories are constructed exactly
once per container.

Resolving an unregistered service throws Autofac's `ComponentNotRegisteredException`;
a factory delegate that fails surfaces as Autofac's `DependencyResolutionException`
wrapper (the original exception is the inner exception). `TryResolve` returns
`false` when the service — or a dependency resolved inside its factory — is not
registered; other factory failures propagate.

## Backend notes

- The module defines no exception types of its own: a sibling
  `ServiceNotRegisteredException` in the shared `HereticalSolutions.DI`
  namespace would collide when both DI backends are referenced, so Autofac's
  native exceptions surface instead.
- `IContainer.IsRegistered` reports whether a registration exists without
  constructing the service; a registered factory that returns `null` is
  therefore reported as registered, while `TryResolve`/`ResolveOptional` treat a
  `null` result as not resolvable.
- `RegisterSingletonWhen` evaluates the predicate once at registration time; a
  `false` predicate skips the registration entirely (emulated).
- `RegisterSingletonAutoActivated` eagerly constructs the registration during
  `Build()` (emulated).
- Scoped services are owned by the lifetime scope that resolves them; Autofac
  performs no scope validation, so resolving a scoped service from the root
  container resolves against the root scope (the Microsoft backend throws under
  `ValidateScopes`).
- `CreateChildScope()` on the registration phase returns a view of the parent's
  registrations that rejects further registration; resolution-phase child scopes
  come from `IResolvableContainer.CreateScope()` and dispose their own services.
- `ObjectInjection` and registration `Metadata` are not supported by the
  backend and report `NotSupported` via `SupportLevel`.

## Example

```csharp
var container = new AutofacRegistrationContainer();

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
    .Initialize(new AutofacRegistrationContainer());
```

## Verification

```bash
dotnet build modules/DI.Autofac/src/HereticalSolutions.DI.Autofac/HereticalSolutions.DI.Autofac.csproj --configuration Release
dotnet test modules/DI.Autofac/tests/HereticalSolutions.DI.Autofac.Tests/HereticalSolutions.DI.Autofac.Tests.csproj
```