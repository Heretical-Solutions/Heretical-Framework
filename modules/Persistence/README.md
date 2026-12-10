# HereticalSolutions.Persistence

Engine-independent persistence for the Heretical Framework. This module split
parses the framework's `PersistenceV3` sources into four packages. Two share the
`HereticalSolutions.Persistence` root namespace; the codegen contract keeps the
`HereticalSolutions.Persistence.Codegen` namespace the generator resolves against:

| Package | Contents |
|---|---|
| `HereticalSolutions.Persistence` | The core runtime: fluent serialization command builder, visitor chain, typed/string/file/stream mediums, and the hand-rolled sequential-binary format with Base64/UTF-8 data conversion. |
| `HereticalSolutions.Persistence.XML` | The BCL `System.Xml` whole-object format, its builder extension, and the dictionary/embedded-value surrogates. |
| `HereticalSolutions.Persistence.JSON` | The Newtonsoft.Json whole-object format (sync/block/async/async-block), its `ToJSON` builder extension, the logged-failure serialization binder, and the `JSONTypeConversionFactory` composing the `TypeConversion` JSON stack (namespace `HereticalSolutions.TypeConversion.JSON.Factories`). Depends on `Newtonsoft.Json` 13.0.3 (exact) — the product's first third-party runtime dependency, declared here in the smallest consuming package. |
| `HereticalSolutions.Persistence.Codegen.Interfaces` | The `GenerateVariantsAttribute` marker contract the persistence source generator resolves by type identity (`HereticalSolutions.Persistence.Codegen`); the generator itself is not shipped. |

The contracts package `HereticalSolutions.Persistence.Interfaces` (the serializer,
visitor, format, medium, and data-converter contracts) is no longer part of this
module: as of D-074 it is promoted to its own module folder
[`modules/Persistence.Interfaces`](../Persistence.Interfaces/README.md), verified
by the `verify-persistence-interfaces` step, and consumed here by `Persistence` and
`Persistence.XML` through an explicit project reference.


The default serialization path — the hand-rolled `SequentialBinaryFormatSerializer`
over BCL streams, Base64, and UTF-8 — is third-party-free and runs on
`net10.0`. The JSON format package is the module's single
third-party consumer (`Newtonsoft.Json`, MIT, exact-pinned in the root
`Directory.Packages.props`); the contracts package and the core package carry no
third-party dependency.

## Optional converters (inert)

The AES and RSA encryption converters and the Zlib and LZ4 compression converters
ship in the core package but compile only when `AES_SUPPORT`, `RSA_SUPPORT`,
`ZLIB_SUPPORT`, or `LZ4_SUPPORT` is defined. None is enabled here: the source
enabled `ZLIB_SUPPORT`/`LZ4_SUPPORT` but vendored neither dependency, and enabled
neither `AES_SUPPORT` nor `RSA_SUPPORT`; `Ionic.Zlib` and `K4os` are not vendored
and their converter defines are not enabled. The
converters therefore land inert with zero third-party references.

## Deferred

All serializer backends except JSON (`YAML`, `CSV`, `Protobuf`), the Unity adapters,
the Unity codegen, the DI binder, and their tests are deferred to later work.

## Provenance

The imported sources, the per-file target hashes, the applied migration changes,
and the excluded source paths are recorded in [`migration.json`](migration.json).
