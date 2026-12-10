# HereticalSolutions.Asynchronous

Core asynchronous execution context contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Asynchronous`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- First-party dependency: `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- Runtime third-party dependencies: none
- License: MIT

`AsyncExecutionContext` carries a `CancellationToken`, an optional `IProgress<float>`, and an optional `ILogger`. The latter preserves the existing public contract without requiring a Logging implementation.

## Scope

Only `AsyncExecutionContext` is included. `AsyncExtensions` and its Logging implementation/progress-helper dependencies are excluded and belong to a separately reviewed Asynchronous.Logging scope. This package does not contain Unity code, `.meta` files, asmdefs, or the discarded `Core` assembly.

## Verification

From the product repository root:

```sh
eng/verify-asynchronous.sh
```

This validates the Logging.Interfaces prerequisite, both target frameworks, focused context tests, package contents and dependency metadata, exact source provenance, and a clean consumer that resolves Logging.Interfaces transitively from the produced local packages.

See the [module dossier](../../docs/migration/modules/asynchronous.md) and [verification evidence](../../docs/migration/modules/asynchronous-verification.md).
