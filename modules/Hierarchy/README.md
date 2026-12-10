# HereticalSolutions.Hierarchy

Engine-independent hierarchy nodes for Heretical Framework: an ordered parent/child tree node, and an
associative variant whose children are keyed in a backing repository.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Hierarchy.Interfaces` | The `IReadOnlyHierarchyNode<TContents>` read surface, the `IHierarchyNode<TContents>` mutation surface, and the `IHierarchySubject<TValue>` accessor. |
| `HereticalSolutions.Hierarchy` | The `HierarchyNode<TContents>` implementation (an ordered child list, a single parent, bidirectional linkage, and `ICleanuppable` teardown) and the `HierarchyFactory` used to build nodes. |
| `HereticalSolutions.Hierarchy.Associative.Interfaces` | The `IReadOnlyAssociativeHierarchyNode<TKey, TContents>` read surface, the `IAssociativeHierarchyNode<TKey, TContents>` mutation surface (children held in a repository contract), and the `IAssociativeHierarchySubject<TKey, TValue>` accessor. |
| `HereticalSolutions.Hierarchy.Associative` | The `AssociativeHierarchyNode<TKey, TContents>` implementation (keyed children in an injected repository, a single parent, and `ICleanuppable` teardown) and the `AssociativeHierarchyFactory` that builds keyed nodes from an injected `RepositoryFactory`. |

All packages target `net10.0`, are MIT-licensed, and depend only on other Heretical
Framework packages and the BCL. `HereticalSolutions.Hierarchy.Interfaces` has no first-party
dependencies. `HereticalSolutions.Hierarchy` consumes the contracts package and the
`HereticalSolutions.LifetimeManagement.Interfaces` cleanup contract.
`HereticalSolutions.Hierarchy.Associative.Interfaces` consumes the `HereticalSolutions.Repositories.Interfaces`
repository contract. `HereticalSolutions.Hierarchy.Associative` consumes the associative contracts, the
repository contract — including the `IRepositoryFactory` it is constructed with and uses to build each
node's dictionary-backed children — and the cleanup contract. There is no DI binder in either family.

## Example

```csharp
using HereticalSolutions.Hierarchy;
using HereticalSolutions.Hierarchy.Factories;

var factory = new HierarchyFactory();

var root = factory.BuildHierarchyNode<string>("root");
var child = factory.BuildHierarchyNode<string>("child");

root.AddChild(child);        // root.Children gains child; child.Parent becomes root
// child.RemoveParent();     // severs the link from the child's side

var associativeFactory =
    new HereticalSolutions.Hierarchy.Associative.Factories.AssociativeHierarchyFactory(
        new HereticalSolutions.Repositories.Factories.RepositoryFactory(null));

var folder = associativeFactory.BuildAssociativeHierarchyNode<string, string>("documents");
var file = associativeFactory.BuildAssociativeHierarchyNode<string, string>("readme");

folder.AddChild(file);       // the folder's children repository maps "readme" to file; file.Parent becomes folder
```

`AddChild`/`SetParent`/`RemoveChild`/`RemoveParent` maintain the link in both directions: the counterpart
is cast to `IHierarchyNode<TContents>` (or `IAssociativeHierarchyNode<TKey, TContents>`) and asked to
record the change. A value that implements only the read-only interface without deriving from
`HierarchyNode<TContents>` (or `AssociativeHierarchyNode<TKey, TContents>`) therefore throws
`InvalidCastException` on the notifying path; a `null` reference does not. Pass the link's
`setAsChildsParent: false` / `addToParentsChildren: false` (or the `removeFromChildsParent: false` /
`removeFromParentsChildren: false`) flags to mutate one side only.

The associative node refuses to change its `Key` while it has a parent — `Key`'s setter throws
`InvalidOperationException`; detach the node first with `RemoveParent()`.

`Cleanup()` tears a node down in both directions: it detaches all children, detaches the node from its
parent, and resets its contents.

## Scope

The contracts packages keep the base `HereticalSolutions.Hierarchy` and
`HereticalSolutions.Hierarchy.Associative` namespaces, matching the module convention where a split
package keeps its namespace root. `IReadOnlyHierarchyNode<TContents>` is declared in the file
`IReadOnlyHierarhyNode.cs` (a source filename spelling); the type name is the correctly spelled
`IReadOnlyHierarchyNode<TContents>`.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Hierarchy
```

Builds both target frameworks, runs the authored tests, inspects package/provenance, and compiles
consumers with the exact declared closures.

See the [module dossier](../../docs/migration/modules/hierarchy.md) and
[verification evidence](../../docs/migration/modules/hierarchy-verification.md).
