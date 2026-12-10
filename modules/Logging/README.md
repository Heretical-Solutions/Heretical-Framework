# HereticalSolutions.Logging

Engine-independent logging pipelines for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Logging`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- First-party dependency: `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- Runtime third-party dependencies: none
- License: MIT

Includes logger and fluent statements, filters, enrichers, builder/factory/resolver APIs, INI settings, internal thread-safe pools, extension methods, and engine-independent sink decorators/console sink. The implementation is self-contained and does not require framework allocation, object-pool, repository, metadata, or persistence modules.

## Example

```csharp
using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;

var resolver = new LoggerBuilder()
    .New()
    .WithEnricher(new SourceTypeEnricher())
    .WithEnricher(new LogTypePrefixEnricher())
    .WithSink(new ConsoleSink())
    .Build();

ILogger logger = resolver.GetDefaultLogger();
logger.Log("Framework initialized");
```

## Scope

Logging.Interfaces is a separate package. Logging.Unity and Logging.Persistence are excluded, as are V1 persistence sinks, `.meta` files, asmdefs, and the discarded `Core` assembly.

## Verification

```sh
eng/verify-logging.sh
```

The command validates Logging.Interfaces, builds both target frameworks, runs focused pipeline tests, inspects the package and provenance, and executes a clean package consumer from the local feed.

See the [module dossier](../../docs/migration/modules/logging.md) and [verification evidence](../../docs/migration/modules/logging-verification.md).
