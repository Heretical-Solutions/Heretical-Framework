# HereticalSolutions.Relations

Engine-independent named-relation graph nodes for Heretical Framework: a bidirectional
directed node that stores its outgoing relations in a backing repository and mirrors the
incoming direction on each counterpart's received-relations list.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Relations.Interfaces` | The `IReadOnlyDirectedNamedGraphNode<TContents>` read surface, the `IDirectedNamedGraphNode<TContents>` mutation surface, and the `RelationDTO<TContents>` descriptor (`Source` reference + `Key`) the read surface exposes. |
| `HereticalSolutions.Relations` | The `DirectedNamedGraphNode<TContents>` implementation: outgoing relations in an injected `IRepository<string, IReadOnlyDirectedNamedGraphNode<TContents>>`, incoming relations mirrored on each counterpart, and `ICleanuppable` teardown. |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL. `HereticalSolutions.Relations.Interfaces` has no
first-party dependencies; `HereticalSolutions.Relations` consumes the contracts package, the
`HereticalSolutions.Repositories.Interfaces` repository contract, and the
`HereticalSolutions.LifetimeManagement.Interfaces` cleanup contract. There is no DI binder and no
factory: the source family declares neither, so the module is binder-less (D-017).

`RelationDTO<TContents>` ships in the contracts package rather than the implementation package
because `IReadOnlyDirectedNamedGraphNode.RelationsReceived` returns it; the contract surface must be
self-contained (D-026).

## Example

```csharp
using System.Collections.Generic;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Relations;

IRepository<string, IReadOnlyDirectedNamedGraphNode<string>> relations =
    new RepositoryFactory(null)
        .BuildDictionaryRepository<string, IReadOnlyDirectedNamedGraphNode<string>>();

var a = new DirectedNamedGraphNode<string>(relations, new List<RelationDTO<string>>())
{
    Contents = "A"
};

var b = new DirectedNamedGraphNode<string>(
    new RepositoryFactory(null)
        .BuildDictionaryRepository<string, IReadOnlyDirectedNamedGraphNode<string>>(),
    new List<RelationDTO<string>>())
{
    Contents = "B"
};

a.AddRelation("friend", b);   // b.RelationsReceived gains (Source: a, Key: "friend")
```

`AddRelation`/`TryAddRelation` notify the counterpart by casting it to
`DirectedNamedGraphNode<TContents>`; a value that implements `IReadOnlyDirectedNamedGraphNode<T>`
without deriving from `DirectedNamedGraphNode<T>` therefore throws `InvalidCastException` on the
notifying path (a `null` value does not). Use `relativeReceivesRelation: false` to add a relation
without notifying.

## Scope

The contracts package keeps the base `HereticalSolutions.Relations` namespace, matching the module
convention where a split package keeps its namespace root.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Relations
```

Builds both target frameworks, runs the authored tests, inspects package/provenance, and compiles
consumers with the exact declared closures.

See the [module dossier](../../docs/migration/modules/relations.md) and
[verification evidence](../../docs/migration/modules/relations-verification.md).
