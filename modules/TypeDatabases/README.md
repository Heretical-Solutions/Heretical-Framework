# HereticalSolutions.TypeDatabases

Engine-independent type databases for Heretical Framework: a bidirectional lookup between a
`System.Type` and a stable identifier, in an integer-hash-keyed and a system-full-name-keyed
variant, plus a factory that indexes every type loaded in the current application domain.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.TypeDatabases.Interfaces` | The `ITypeDatabase<TTypeID>` contract: type/identifier existence checks, both lookup directions, add and remove, and the enumeration of all types and all identifiers. |
| `HereticalSolutions.TypeDatabases` | The `HashTypeDatabase` (`ITypeDatabase<int>`, keyed by a hash of the type's full name), the `FullNameTypeDatabase` (`ITypeDatabase<string>`, keyed by `Type.FullName`), the `TypeDatabaseFactory` that builds each database from every type loaded in the current application domain, and the reflection helper `HereticalSolutions.TypeHelpers.GetAllTypesInAllAssemblies`. |

All packages target `net10.0` and are MIT-licensed.
`HereticalSolutions.TypeDatabases.Interfaces` has no first-party dependencies.
`HereticalSolutions.TypeDatabases` maps its types through an injected `IOneToOneMap<TValue1,TValue2>`
(so no type and identifier can be associated twice in either direction), and its `TypeDatabaseFactory`
is constructed with an `OneToOneMapFactory` and a factory for the underlying one-to-one map. There is
no dependency-injection binder.

## Example

```csharp
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.TypeDatabases;
using HereticalSolutions.TypeDatabases.Factories;

var factory = new TypeDatabaseFactory(new OneToOneMapFactory(null));

// Index every type loaded in the current application domain, keyed by an integer hash of the full name.
HashTypeDatabase byHash = factory.BuildHashTypeDatabase();

// Or keyed by the type's System.Type.FullName.
FullNameTypeDatabase byFullName = factory.BuildFullNameTypeDatabase();

if (byHash.TryGetIDByType(typeof(string), out int id))
{
    // id is the identifier; the reverse direction agrees.
    Type roundTripped = byHash.TryGetTypeByID(id, out Type type) ? type : null;
}
```

Both databases derive their identifier from the type's `Type.FullName`, so a type whose `FullName` is
`null` — for example an open generic type parameter such as `typeof(List<>).GetGenericArguments()[0]` —
is not a valid entry: `FullNameTypeDatabase.TryAdd` throws `ArgumentNullException` from the underlying
map, and `HashTypeDatabase.TryAdd` throws `NullReferenceException` when it splits that `null` full name.

`TypeHelpers.GetAllTypesInAllAssemblies` enumerates `AppDomain.CurrentDomain.GetAssemblies()`. An
assembly that cannot return all of its types raises `ReflectionTypeLoadException`; the helper writes
each loader exception's `Message` to the console (`Console.WriteLine`) and continues with the remaining
assemblies rather than aborting.

## Scope

The contracts package keeps the base `HereticalSolutions.TypeDatabases` namespace, matching the module
convention where a split package keeps its namespace root. The reflection helper `TypeHelpers` is
declared in the root `HereticalSolutions` namespace so that `TypeDatabaseFactory` can reach it without
an additional using.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/TypeDatabases
```

Builds both target frameworks, runs the authored tests, inspects package/provenance, and compiles
consumers with the exact declared closures.

See the [module dossier](../../docs/migration/modules/typedatabases.md) and
[verification evidence](../../docs/migration/modules/typedatabases-verification.md).
