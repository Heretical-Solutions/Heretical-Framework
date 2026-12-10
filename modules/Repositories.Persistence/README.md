# HereticalSolutions.Repositories.Persistence

Engine-independent persistence visitor for Heretical Framework repositories.

## Package

- Package ID: `HereticalSolutions.Repositories.Persistence`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Repositories`, `HereticalSolutions.Repositories.Interfaces`, `HereticalSolutions.Persistence.Interfaces`, `HereticalSolutions.Persistence.Codegen.Interfaces`, `HereticalSolutions.Logging.Interfaces`
- License: MIT

Contains the `RepositoryVisitor<TKey, TValue>` serialization visitor. It handles the two repository contracts (`IRepository<TKey, TValue>` / `IReadOnlyRepository<TKey, TValue>`): saving decomposes the repository's entries into the shared `RepositoryDTO`, loading rebuilds a dictionary-backed repository from that DTO, and populating clears the target repository and re-adds the freshly loaded entries. The class is annotated with the persistence codegen marker (`GenerateVariantsAttribute`, `Family = "Visitor"`) for a future variant generator; no generated partials ship here.

It does not contain repository implementations, the persistence pipeline, serialization formats, DI composition, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

## Example

```csharp
using HereticalSolutions.Persistence;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Repositories.Persistence;

// serializer and type resolver arrive from the persistence pipeline.
var visitor = new RepositoryVisitor<string, int>(
    typeResolver,
    repositoryFactory);

if (visitor.CanVisit(repository))
{
    visitor.VisitSave(serializer, repository);
}
```

## Scope

The package keeps the base `HereticalSolutions.Repositories.Persistence` namespace, matching the module convention where a repository package keeps the `HereticalSolutions.Repositories` namespace root.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Repositories.Persistence
```

Builds both target frameworks, runs the authored tests, inspects package/provenance, and compiles a consumer with the exact declared closure.

See the [module dossier](../../docs/migration/modules/repositories-persistence.md) and [verification evidence](../../docs/migration/modules/repositories-persistence-verification.md).
