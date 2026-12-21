# HereticalSolutions.ProceduralEnums.Persistence

Persistence integration for the Heretical Framework procedural enums: serialize
an enum **member** or **flag set** to a stable, human-readable form and back —
always by `Value`, never by `Index` (indices are build-order-dependent and not
stable across builds).

## Package

| Package ID | Contents |
|---|---|
| `HereticalSolutions.ProceduralEnums.Persistence` | `ProcEnumMemberVisitor<TValue, TEnum>` (member ↔ its value string), `ProcEnumFlagsVisitor<TValue, TEnum>` (flag set ↔ one string per member, ascending index order), the `IProcEnumRegistryArgument<TValue, TEnum>` / `ProcEnumRegistryArgument<TValue, TEnum>` registry command argument, and the `SerializerBuilderExtensionsProcEnum.WithRegistry` builder extension. |

The package targets `net10.0`, is MIT-licensed, and depends only on other
Heretical Framework packages and the BCL: `HereticalSolutions.Persistence`
(the concrete `SerializationCommandBuilder` the extension extends),
`HereticalSolutions.Persistence.Interfaces` (`ISerializer` /
`ISerializationVisitor`), `HereticalSolutions.Metadata.Interfaces` (the command
argument container the visitors read the registry from — reached transitively
through `HereticalSolutions.Persistence.Interfaces`), and
`HereticalSolutions.ProceduralEnums.Interfaces`.

## Example

Register the visitor for the visitable type in the pipeline's type-visitor
repository, then supply the registry as a command argument:

```csharp
using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Builders;
using HereticalSolutions.Persistence.Factories;
using HereticalSolutions.Persistence.Visitors;
using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;
using HereticalSolutions.ProceduralEnums.Persistence;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

var registry = new ProcEnumFactory()
    .Build<string, EPermission>(new[] { ("READ", 0), ("WRITE", 0) });

var typeVisitors = new RepositoryFactory(null)
    .BuildDictionaryRepository<Type, ISerializationVisitor>();
typeVisitors.Add(typeof(EPermission), new ProcEnumMemberVisitor<string, EPermission>());
typeVisitors.Add(typeof(ProcEnumFlags<string, EPermission>),
    new ProcEnumFlagsVisitor<string, EPermission>());
typeVisitors.Add(typeof(string[]), new ArrayVisitor(new TypeResolver()));

var persistenceFactory = new PersistenceFactory(new RepositoryFactory(null));
var serializer = persistenceFactory.BuildSerializer();
var medium = persistenceFactory.BuildMemoryStreamMedium();

SerializationCommandBuilder builder = persistenceFactory.BuildSerializerBuilder();
builder.NewCommand();
builder.WithRegistry(registry);
builder.WithVisitor(new RootSerializerVisitor(
    new TypeVisitor(typeVisitors),
    embeddingVisitor: null,
    new DefaultVisitor()));
builder.ToSequentialBinary();
builder.AsMedium(() => medium);
builder.Build(serializer);

serializer.Serialize(registry["READ"]);          // member → "READ"

medium.InitializeRead();
serializer.Deserialize<EPermission>(out var loaded);   // "READ" → the same singleton
```

## Behavior

- **By `Value`, never by `Index`** — a member serializes as its value string; a
  flag set serializes as one string per set member in ascending index order.
- **Registry via command argument** — the visitors read the target registry from
  the current command's arguments (`.WithRegistry(registry)`); they are never
  constructor-injected with it. Loading or populating without the argument
  fails (`false` + a logged error).
- **Strict fail on unknown values** — an unknown value string on load fails the
  operation (`false` + a logged error); there is no lenient skip mode. Non-string
  value types are converted back from their string form (invariant culture); an
  unconvertible string fails the same way.
- **Populate is load-and-report at this level** — members and flag sets are
  immutable, so the visitors resolve the value and the containing populate
  context assigns it into the holder.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/ProceduralEnums.Persistence
```

Builds the package, runs the module test suite (authored: argument and builder
extension suites, both visitors' behavior suites, and full-pipeline round-trips
through the real serializer stack), inspects package/provenance, and compiles a
consumer against the exact declared closure.

See the [module dossier](../../docs/migration/modules/procedural-enums-persistence.md).
