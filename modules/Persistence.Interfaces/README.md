# HereticalSolutions.Persistence.Interfaces

Engine-independent persistence contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Persistence.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Metadata.Interfaces`, `HereticalSolutions.Logging.Interfaces`, `HereticalSolutions.Asynchronous`
- License: MIT

Contains the backend-agnostic persistence contracts: the `ISerializer` family (`ISerializer`, `ISerializerWithMediumControls`, `ISerializerWithCommandStack`, `ISerializerWithCommandStackInternal`, and their block/async variants), the format, medium, and data-converter interfaces, the visitor/visitable surface, the serialization-command and argument contracts, and the `FormatContext`/`DataConversionContext`/DTO descriptors. It does not contain any serializer implementation, format backends, Unity integration, `.meta` files, asmdefs, or the discarded `Core` assembly.

`ISerializer` composes the whole-object pipeline (visitor to format to data converter to medium) and extends the read/write lifecycle and IO-destination contracts; the block and asynchronous variants mirror the same shape for windowed and async operations. The command builder defers format/converter/medium construction until the command is committed, and consumers configure it through `ISerializerWithCommandStack.New()`/`Modify()`.

This package is the module-boundary promotion of the contracts previously packaged inside `modules/Persistence`; the core, XML, and codegen-marker packages remain in the `HereticalSolutions.Persistence` module and depend on this contract package.

## Example

```csharp
using HereticalSolutions.Persistence;

// The serializer implementation arrives in the HereticalSolutions.Persistence package.
ISerializer serializer = /* a serializer */;
serializer.New().AsCachedBytes().Build(/* the serializer's command-stack surface */);
```

## Scope

The `.Interfaces` package keeps the base `HereticalSolutions.Persistence` namespace, matching the merged convention where a `.Interfaces` package keeps the contract namespace.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Persistence.Interfaces
```

Builds both target frameworks, runs the authored contract tests, inspects package/provenance, and compiles a contracts-only consumer with the exact declared closure.

See the [module dossier](../../docs/migration/modules/persistence-interfaces.md) and [verification evidence](../../docs/migration/modules/persistence-interfaces-verification.md).
