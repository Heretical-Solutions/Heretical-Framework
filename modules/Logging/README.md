# HereticalSolutions.Logging

Engine-independent logging pipelines for Heretical Framework. The module
folder carries two packages:

| Package | Contents |
|---|---|
| `HereticalSolutions.Logging` | Logger and fluent statements, filters, enrichers, builder/factory/resolver APIs, INI settings, internal thread-safe pools, extension methods, and engine-independent sink decorators/console sink. Self-contained; does not require framework allocation, object-pool, repository, metadata, or persistence modules. |
| `HereticalSolutions.Logging.Persistence` | The file-sink persistence integration: `FileSink` writes log entries as raw appended text lines through the persistence stack, and `LoggerPersistenceFactory` builds the sink from a persistence factory and path settings. First-party dependencies only (`HereticalSolutions.Logging.Interfaces`, `HereticalSolutions.Persistence.Interfaces`, `HereticalSolutions.Persistence`); no third-party dependency. |

## Package

- Package IDs: `HereticalSolutions.Logging`, `HereticalSolutions.Logging.Persistence`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- First-party dependencies: `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (core); `HereticalSolutions.Logging.Interfaces`, `HereticalSolutions.Persistence.Interfaces`, and `HereticalSolutions.Persistence` `0.1.0-alpha.1` (Logging.Persistence)
- Runtime third-party dependencies: none
- License: MIT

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

File-sink persistence integration:

```csharp
using HereticalSolutions.Logging.Factories;
using HereticalSolutions.Persistence;

var sink = new LoggerPersistenceFactory()
    .BuildFileSink(
        persistenceFactory,
        pathSettings);

sink.Emit(entry);
```

## Scope

Logging.Interfaces is a separate module. Logging.Unity remains excluded. The
`Logging.Persistence` source family lands here under an owner-authorized
single-stack scope decision (owner-approved 2026-12-14 standalone migration;
decision ID assigned at integration): the source's superseded legacy file sink
and its factory overload are excluded, and the accepted sink and factory land
as `FileSink`/`BuildFileSink`; the exact source generation names and the full
scope decision are recorded in `migration.json` and the module dossier. `.meta`
files, asmdefs, and the discarded `Core` assembly are excluded.

## Verification

```sh
eng/verify-logging.sh
```

The command validates Logging.Interfaces, builds the module's projects
(including `HereticalSolutions.Logging.Persistence`), runs the module's
focused pipeline and persistence-sink tests, inspects the core package and
provenance, and executes a clean package consumer from the local feed. A
dedicated `HereticalSolutions.Logging.Persistence` pack/inspect/consumer CI
step is a documented follow-up (separate post-merge PR per D-077).

See the [module dossier](../../docs/migration/modules/logging.md) and [verification evidence](../../docs/migration/modules/logging-verification.md).