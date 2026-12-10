# HereticalSolutions.Logging.Interfaces

Engine-independent contracts for Heretical Framework logging pipelines.

## Package

- Package ID: `HereticalSolutions.Logging.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime third-party dependencies: none
- License: MIT

Contains the `ILogger`, `ILoggerResolver`, log statement/entry, pipeline, builder, filter, enricher, sink, pool, severity/type, settings, and logging-constant contracts. It does not contain logger implementations, Unity integration, persistence sinks, `.meta` files, asmdefs, or the discarded `Core` assembly.

This package is a prerequisite of Asynchronous core because `AsyncExecutionContext.ProgressLogger` exposes `ILogger`. It does not implement progress helpers itself.

## Verification

Run from the product repository root:

```sh
eng/verify-logging-interfaces.sh
```

The command restores with lock files, builds both target frameworks, runs contract tests, packs the library, inspects its contents and provenance, and compiles a clean consumer against the packaged interfaces.

## Related documents

- [Module dossier](../../docs/migration/modules/logging-interfaces.md)
- [Math package](../Math/README.md)
