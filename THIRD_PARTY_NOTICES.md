# Third-Party Notices

Heretical Framework's first-party source and documentation are licensed under [MIT](LICENSE).

The Math, Logging.Interfaces, Asynchronous, and Allocations packages have **no runtime third-party package dependencies**. They contain only first-party assemblies/XML documentation, the product MIT license, and module READMEs. First-party dependencies are limited to Logging → Logging.Interfaces, DI → DI.Interfaces, LifetimeManagement → LifetimeManagement.Interfaces, DAG → DAG.Interfaces, Random → Random.Interfaces, UUID.Generation → UUID.Generation.Interfaces + Logging, TextEnrichers → TextEnrichers.Interfaces + Logging.Interfaces, Metadata → Metadata.Interfaces, Blackboard → Blackboard.Interfaces, Bags variants → their declared LifetimeManagement/Allocations/DI/Bags interfaces, FloatingOrigin → FloatingOrigin.Interfaces, FloatingOrigin.DI → FloatingOrigin + FloatingOrigin.Interfaces + DI.Interfaces, SpacePartitioning → SpacePartitioning.Interfaces, Frustum → Frustum.Interfaces + SpacePartitioning.Interfaces, Volumes.Interfaces → SpacePartitioning.Interfaces, Volumes → Volumes.Interfaces + SpacePartitioning.Interfaces + SpacePartitioning, Grid → Grid.Interfaces, Culling.Interfaces → Frustum.Interfaces + SpacePartitioning.Interfaces + Volumes.Interfaces, Culling → those three plus Culling.Interfaces + Frustum + SpacePartitioning, BidirectionalMaps → BidirectionalMaps.Interfaces + LifetimeManagement.Interfaces + Stateful.Interfaces + Logging (plus decorator-specific contracts), MVVM → MVVM.Interfaces + LifetimeManagement.Interfaces + Logging, Asynchronous → Logging.Interfaces and Allocations' declared synchronous/Async interface and Asynchronous edges, Networking.FileTransfer.Interfaces → no package dependency with Networking.FileTransfer → Networking.FileTransfer.Interfaces + Logging.Interfaces, and Readline → Readline.Interfaces with optional Readline.DI → Readline + Readline.Interfaces + DI.Interfaces. No third-party binary or test dependency is included in those packages.

Frustum.Interfaces and Frustum likewise have no third-party runtime dependency or adapted source. Frustum references only the SpacePartitioning.Interfaces package; it does not convey SpacePartitioning implementation assemblies or their BepuPhysics/Box2D adaptation notices.

Volumes.Interfaces and Volumes contain no third-party runtime dependency or adapted source. Volumes.Interfaces depends on SpacePartitioning.Interfaces. Volumes additionally depends on Volumes.Interfaces and the SpacePartitioning implementation, whose own package conveys the existing BepuPhysics/Box2D adaptation notices and license texts; Volumes itself adds no new attribution or license payload.

Grid.Interfaces and Grid contain no third-party runtime dependency or adapted source. Grid depends only on Grid.Interfaces; neither package conveys SpacePartitioning, Persistence, DI, Unity, native, or additional attribution/license payloads.

Culling.Interfaces and Culling contain no third-party runtime dependency or adapted source. Culling.Interfaces depends on Frustum.Interfaces, SpacePartitioning.Interfaces, and Volumes.Interfaces. Culling additionally depends on Culling.Interfaces, Frustum, SpacePartitioning, and Volumes.Interfaces; it conveys neither the Volumes implementation nor any new attribution, and the Frustum/SpacePartitioning packages retain their own notices.

Particles.Interfaces and Particles contain no third-party runtime dependency or adapted source. Particles.Interfaces has no package dependency; Particles depends only on Particles.Interfaces. The core uses BCL/`System.Numerics` and `System.Runtime.InteropServices` (unsafe pointer/span access and `Marshal` unmanaged pooling) with no P/Invoke, native library, compiled binary, or new attribution/license payload.

Networking.FileTransfer.Interfaces and Networking.FileTransfer contain no third-party runtime dependency or adapted source. Networking.FileTransfer.Interfaces has no package dependency (its source `Logging.Interfaces` edge is dropped as unused); Networking.FileTransfer depends on Networking.FileTransfer.Interfaces and Logging.Interfaces. Both use only BCL (`System.Net.Http`, `System.Net.Sockets`, `System.IO`, `System.Security.Cryptography`, `System.Buffers`, `System.Text`) with no P/Invoke, native library, compiled binary, or new attribution/license payload; PersistenceV3 is not referenced (D-039).

Readline.Interfaces, Readline, and Readline.DI contain no third-party runtime dependency or adapted source. Readline.Interfaces has no package dependency; Readline depends only on Readline.Interfaces and remains container-agnostic, while the optional Readline.DI depends on Readline, Readline.Interfaces, and DI.Interfaces. All three use only BCL (`System`, `System.Collections.Generic`, `System.Text`) with no P/Invoke, native library, compiled binary, or new attribution/license payload.

## Runtime third-party package dependencies

### Persistence.JSON — Newtonsoft.Json 13.0.3

- `HereticalSolutions.Persistence.JSON` (landed at D-075, 2026-12-05) introduces the
  product's **first runtime third-party package dependency**: Newtonsoft.Json, exact-pinned
  `[13.0.3]` (exact-only) in the root `Directory.Packages.props`; within the Persistence
  module it is declared **only** in
  `modules/Persistence/src/HereticalSolutions.Persistence.JSON` — the smallest project that
  consumes it. No contracts package, core package, or TypeConversion package carries it.
- Second consumer: `HereticalSolutions.Entities.Prototypes` (landed 2026-12-13, owner-approved
  parallel batch; decision ID assigned at integration) declares the same exact pin in
  `modules/Entities/src/HereticalSolutions.Entities.Prototypes` for prototype JSON parsing.
  The pin, license text, and transitive inventory are unchanged.
- Third consumer: `HereticalSolutions.FileTracking` (landed 2026-12-17, owner-approved
  batch 7; decision ID assigned at integration) declares the same exact pin in
  `modules/FileTracking/src/HereticalSolutions.FileTracking` for the `.gmeta` metadata JSON
  (`FileMetadata`'s `Save`/`Load` and `[JsonProperty]` surface). The pin, license text, and
  transitive inventory are unchanged — the committed FileTracking `packages.lock.json` records
  `Newtonsoft.Json 13.0.3` with an empty dependency map for `net10.0` — and the FileTracking
  package conveys only first-party assemblies/XML documentation, the product MIT license, and
  the module README; the Newtonsoft package itself remains a declared dependency, not a
  conveyed payload.
- Third consumer: `HereticalSolutions.Networking` (landed 2026-12-17, owner-approved
  batch-7 re-run; decision ID assigned at integration) declares the same exact pin in
  `modules/Networking/src/HereticalSolutions.Networking` for protocol-graph JSON loading
  (`ProtocolGraphConfigLoader`) and protocol-graph DTO serialization. The pin, license text,
  and transitive inventory are unchanged.
- Consumer: `HereticalSolutions.Codegen` (landed 2026-12-17, owner-approved batch 8;
  decision ID assigned at integration) declares the same exact pin in
  `modules/Codegen/src/HereticalSolutions.Codegen` for `.gmeta` incremental-generation
  metadata serialization (`GenerationMetadata`/`GeneratedFileMetadata` with their
  `[JsonProperty]` surface and `Save`/`Load`). The pin, license text, and transitive
  inventory are unchanged — the committed Codegen `packages.lock.json` records
  `Newtonsoft.Json 13.0.3` with an empty dependency map for `net10.0` — and the Codegen
  package conveys only first-party assemblies/XML documentation, the product MIT license,
  and the module README; the Newtonsoft package itself remains a declared dependency, not
  a conveyed payload. See the Codegen section below.
- Consumer: `HereticalSolutions.DiligentScript.Node` (landed 2026-12-17, owner-approved
  batch 9; decision ID assigned at integration) declares the same exact pin in
  `modules/DiligentScript.Node/src/HereticalSolutions.DiligentScript.Node` for the `.dsnode`
  graph document JSON (de)serializer (`DiligentGraphSerializer`'s `JsonConvert`/
  `JsonSerializerSettings` surface). The pin, license text, and transitive inventory are
  unchanged — the committed Node `packages.lock.json` records `Newtonsoft.Json 13.0.3` with
  an empty dependency map for `net10.0` — and the Node package conveys only first-party
  assemblies/XML documentation, the product MIT license, and the module README; the
  Newtonsoft package itself remains a declared dependency, not a conveyed payload. See the
  module dossier.
- Source: <https://github.com/JamesNK/Newtonsoft.Json> (NuGet package `Newtonsoft.Json`
  13.0.3). Dependency form: NuGet package reference, runtime (not build-only, not vendored —
  consumers resolve the package from the configured feed).
- License: MIT (SPDX `MIT`), copyright (c) 2007 James Newton-King; nuspec
  `<license type="expression">MIT</license>`. Exact text:
  [licenses/Newtonsoft.Json-13.0.3-LICENSE.txt](licenses/Newtonsoft.Json-13.0.3-LICENSE.txt)
  (already indexed in [licenses/README.md](licenses/README.md) and previously recorded as
  the TestHost test-only transitive at the same version).
- Transitive inventory: **none** on the product target frameworks — the 13.0.3 nuspec
  dependency groups for `.NETStandard2.0` and `net6.0` are empty (verified from the package),
  and the committed `packages.lock.json` records `Newtonsoft.Json 13.0.3` with empty
  dependency maps for `net10.0`.
- Local modifications: none. Distributed files: the `HereticalSolutions.Persistence.JSON`
  package conveys only first-party assemblies/XML documentation, the product MIT license, and
  the module README; the Newtonsoft package itself is a declared dependency, not a conveyed
  payload. No corresponding-source obligation beyond the published NuGet package; no NOTICE
  file in the package.
- Version resolution record: the ledger's earlier 13.0.4 figure was a Networking.ECS
  observation, not a Persistence.JSON pin; 13.0.3 is the version the source test runner
  actually resolved at the migration pin (see `docs/migration/third-party-ledger.md`).

### Persistence.CSV — CsvHelper 33.1.0

- `HereticalSolutions.Persistence.CSV` (landed 2026-12-13, owner-approved routine scope)
  introduces the product's **second runtime third-party package dependency**: CsvHelper,
  exact-pinned `[33.1.0]` (exact-only) in the root `Directory.Packages.props` and declared
  **only** in `modules/Persistence/src/HereticalSolutions.Persistence.CSV` — the smallest
  project that consumes it. No contracts package, core package, or other format package
  carries it.
- Source: <https://joshclose.github.io/CsvHelper/> (nuspec `projectUrl`; upstream repository
  `joshclose/CsvHelper`; NuGet package `CsvHelper` 33.1.0). Dependency form: NuGet package
  reference, runtime (not build-only, not vendored — consumers resolve the package from the
  configured feed).
- License: **dual expression `MS-PL OR Apache-2.0`** (nuspec
  `<license type="expression">MS-PL OR Apache-2.0</license>`); the product elects and uses
  the **Apache-2.0** option. The upstream LICENSE file is a combined dual-license document
  (MS-PL text followed by the Apache License, Version 2.0 text); its exact text is captured
  at [licenses/CsvHelper-33.1.0-LICENSE.txt](licenses/CsvHelper-33.1.0-LICENSE.txt) (indexed
  in [licenses/README.md](licenses/README.md)). The expression is identical at 33.0.1,
  33.1.0 and 34.1.0 — no version-specific license change across the reviewed range.
- Transitive inventory: **none** on the product target framework — the 33.1.0 nuspec
  `net8.0`/`net9.0` dependency groups are empty (verified from the package), and the
  committed `packages.lock.json` records `CsvHelper 33.1.0` with no transitive dependencies
  for `net10.0`. (The `netstandard2.1` group's `Microsoft.CSharp` 4.7.0 does not apply to a
  `net10.0` consumer.)
- Local modifications: none. Distributed files: the `HereticalSolutions.Persistence.CSV`
  package conveys only first-party assemblies/XML documentation, the product MIT license,
  and the module README; the CsvHelper package itself is a declared dependency, not a
  conveyed payload. No corresponding-source obligation beyond the published NuGet package.
- Version resolution record: the source test runner resolved **33.0.1** at the migration pin
  (`Tools/PersistenceV3TestRunner/bin/Debug/net8.0/PersistenceV3TestRunner.deps.json`); the
  ledger had earlier recorded 33.1.0. The owner-approved handoff directed the "latest stable
  CsvHelper compatible with net10.0"; the latest stable is 34.1.0, but **34.0.0 removed the
  `CsvHelper.Configuration` namespace the source code uses** (build-verified), so the latest
  source-API-compatible stable is **33.1.0** — net9.0 library (best fit under the net10.0-only
  policy) with empty dependency groups; every symbol the source uses is API-identical
  (verified by the 0-warning build and the passing test suite). The 33.0.1-vs-33.1.0
  discrepancy is recorded here and in `docs/migration/third-party-ledger.md`.

### Persistence.YAML — YamlDotNet 18.1.2

- **Security version bump (2026-12-29):** the central exact pin moved `[18.1.1]` → `[18.1.2]`
  for CVE-2026-142212 / GHSA-r5w3-c3gf-w53h (uncontrolled recursion in
  `YamlSequenceNode`/`YamlMappingNode.GetHashCode` → an uncatchable `StackOverflowException`
  via `YamlStream.Load`; high severity). 18.1.2 is the only patched version and a drop-in
  patch (no API or dependency changes); every consumer `packages.lock.json` was re-locked, and
  the animation-unified rework's `HereticalSolutions.CharacterAnimation` was added as a fourth
  (transitive, via AnimationRetargeting) consumer. The MIT license text is unchanged — the
  license captured below (filed under the 18.1.1 name) is byte-identical for 18.1.2.
- `HereticalSolutions.Persistence.YAML` (landed 2026-12-13, owner-approved routine scope,
  five-module parallel batch) introduces the product's **third runtime third-party package
  dependency**: YamlDotNet, exact-pinned `[18.1.2]` (exact-only) in the root
  `Directory.Packages.props` and, within the Persistence module, declared **only** in
  `modules/Persistence/src/HereticalSolutions.Persistence.YAML` — the smallest project that
  consumes it. No contracts package or other format package carries it.
- Second consumer: `HereticalSolutions.Animation` (landed 2026-12-17, owner-approved
  batch 8; decision ID assigned at integration) declares the same exact pin in
  `modules/Animation/src/HereticalSolutions.Animation` for the animation clip/timeline YAML
  wire format (`AnimationSerializer`'s `SerializerBuilder`/`DeserializerBuilder` pipeline and
  `RoundTripFloatYamlTypeConverter`). The pin, license text, and transitive inventory are
  unchanged — the committed Animation `packages.lock.json` records `YamlDotNet 18.1.2` with
  an empty dependency map for `net10.0` — and the Animation package conveys only first-party
  assemblies/XML documentation, the product MIT license, and the module README; the YamlDotNet
  package itself remains a declared dependency, not a conveyed payload.
- Third consumer: `HereticalSolutions.AnimationRetargeting` (landed 2026-12-17, owner-approved
  batch 8 wave 2; decision ID assigned at integration) declares the same exact pin in
  `modules/AnimationRetargeting/src/HereticalSolutions.AnimationRetargeting` for the
  retargeting-configuration YAML wire format (`RetargetingSerializer`'s
  `SerializerBuilder`/`DeserializerBuilder` pipeline registering the Animation family's shared
  `RoundTripFloatYamlTypeConverter`, plus the `YamlDotNet.Core.YamlException` catch in its
  strict-parse paths). The pin, license text, and transitive inventory are unchanged — the
  committed AnimationRetargeting `packages.lock.json` records `YamlDotNet 18.1.2` with an empty
  dependency map for `net10.0` — and the package conveys only first-party assemblies/XML
  documentation, the product MIT license, and the module README; the YamlDotNet package itself
  remains a declared dependency, not a conveyed payload.
- Source: <https://github.com/aaubry/YamlDotNet> (nuspec `projectUrl`/`repository`; NuGet
  package `YamlDotNet` 18.1.2). Dependency form: NuGet package reference, runtime (not
  build-only, not vendored — consumers resolve the package from the configured feed).
- License: **MIT** (nuspec `<license type="expression">MIT</license>`), copyright
  "Copyright (c) Antoine Aubry and contributors" (nuspec); the exact upstream
  `LICENSE.txt` text at the package's repository commit
  `2ed3325a9869c5b7109b7dda0cb17fe4294abbaa` is captured at
  [licenses/YamlDotNet-18.1.1-LICENSE.txt](licenses/YamlDotNet-18.1.1-LICENSE.txt)
  (indexed in [licenses/README.md](licenses/README.md)).
- Transitive inventory: **none** — every 18.1.2 nuspec dependency group (including the
  native `net10.0` group) is empty (verified from the package), and the committed
  `packages.lock.json` records `YamlDotNet 18.1.2` with no transitive dependencies for
  `net10.0`.
- Local modifications: none. Distributed files: the `HereticalSolutions.Persistence.YAML`
  package conveys only first-party assemblies/XML documentation, the product MIT license,
  and the module README; the YamlDotNet package itself is a declared dependency, not a
  conveyed payload. No corresponding-source obligation beyond the published NuGet package;
  no NOTICE file in the package.
- Version resolution record: the source test runner resolved **16.3.0** at the migration
  pin (`Tools/PersistenceV3TestRunner/bin/Debug/net8.0/PersistenceV3TestRunner.deps.json`);
  the ledger had earlier recorded 18.0.0 from source notices. The owner-approved handoff
  directed the "latest stable YamlDotNet compatible with net10.0"; the latest stable is
  **18.1.1**, which ships a native `net10.0` target group and zero dependencies. Every
  symbol the source uses (`SerializerBuilder`/`DeserializerBuilder`, `ISerializer.Serialize`,
  `IDeserializer.Deserialize`) is API-identical across the 16.3.0→18.1.1 range (verified by
  the 0-warning build and the passing test suite). The version discrepancy is recorded here
  and in `docs/migration/third-party-ledger.md`.

### Persistence.Protobuf — protobuf-net 2.4.9

- `HereticalSolutions.Persistence.Protobuf` (landed 2026-12-13, owner-approved routine
  scope, five-module parallel batch) introduces protobuf-net as a runtime third-party
  package dependency of the Persistence module, exact-pinned `[2.4.9]` (exact-only) in the
  root `Directory.Packages.props` and declared **only** in
  `modules/Persistence/src/HereticalSolutions.Persistence.Protobuf` — the smallest project
  that consumes it. No contracts package, core package, or other format package carries it.
- Source: <https://github.com/mgravell/protobuf-net> (nuspec `projectUrl`; the repository
  has moved to `protobuf-net/protobuf-net`; NuGet package `protobuf-net` 2.4.9).
  Dependency form: NuGet package reference, runtime (not build-only, not vendored —
  consumers resolve the package from the configured feed).
- License: **Apache-2.0** (nuspec `<license type="expression">Apache-2.0</license>`;
  `licenseUrl` <https://licenses.nuget.org/Apache-2.0>). The upstream repository's
  `Licence.txt` is a short notice: an Apache-2.0 grant for the .NET implementation, a
  provenance note that the core Protocol Buffers technology is Google's BSD-licensed work,
  and a logo-copyright note. Its exact text is captured, followed by the full canonical
  Apache License 2.0 text, at
  [licenses/protobuf-net-2.4.9-LICENSE.txt](licenses/protobuf-net-2.4.9-LICENSE.txt)
  (indexed in [licenses/README.md](licenses/README.md)). The nuspec's repository commit
  (`f4bacb1a94c86e4e47de93e1a4627e3c37fd88ed`) is not resolvable in the moved repository;
  the upstream notice was captured from the current `main` branch. The 2.4.9 nupkg carries
  no embedded license file.
- Transitive inventory (measured on `net10.0` from the committed lock):
  `System.ServiceModel.Primitives` 4.5.3, `System.Private.ServiceModel` 4.5.3, and
  `Microsoft.NETCore.Platforms` 2.1.0 — Microsoft corefx packages whose nuspec
  `licenseUrl` is the corefx `LICENSE.TXT`; the Microsoft .NET Library terms already
  evidenced at
  [licenses/Microsoft.NETCore.Platforms-1.1.0-LICENSE.txt](licenses/Microsoft.NETCore.Platforms-1.1.0-LICENSE.txt)
  and
  [licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt)
  cover the same terms family. The 2.4.9 `netstandard2.0` group also lists
  `System.Reflection.Emit`/`.Lightweight` 4.3.0, `System.Reflection.TypeExtensions` 4.4.0,
  and `System.Xml.XmlSerializer` 4.3.0, which contribute no assets to a `net10.0`
  consumer (absent from the resolved target graph).
- Local modifications: none. Distributed files: the
  `HereticalSolutions.Persistence.Protobuf` package conveys only first-party
  assemblies/XML documentation, the product MIT license, and the module README; the
  protobuf-net package itself is a declared dependency, not a conveyed payload. No
  corresponding-source obligation beyond the published NuGet package; no NOTICE file in
  the package.
- Version resolution record: the pinned sources record **no** package reference — no
  `packages.config`/`csproj`/`deps.json` resolution of protobuf-net exists at the pin (the
  source test runner's `bin` carries no protobuf assembly), and the ledger's earlier 3.2.56
  figure corresponds to the `protobuf-net.Core` 3.x line, not the classic `protobuf-net`
  package whose `ProtoBuf.Serializer` API the sources use. The owner-approved handoff
  directed the "latest stable protobuf-net 2.x compatible with net10.0": **2.4.9** is the
  latest stable 2.x — a `netstandard2.0` library consumable from `net10.0`, verified by
  restore under the audit settings, the 0-warning Release build, and the round-trip tests.
  The API surface used (`ProtoBuf.Serializer.Serialize(Stream, object)` /
  `ProtoBuf.Serializer.Deserialize(Type, Stream)`) was verified against the package on
  `net10.0` before landing.

### DearImGui — ImGui.NET 1.91.6.1 + Silk.NET 2.23.0 (+ native Dear ImGui/SDL2)

- `HereticalSolutions.DearImGui` (landed 2026-12-14, owner-approved third-party batch;
  decision ID assigned at integration) introduces the product's **first native-bearing
  runtime dependency set**: `ImGui.NET` exact-pinned `[1.91.6.1]`, `Silk.NET.SDL`
  `[2.23.0]`, and `Silk.NET.Maths` `[2.23.0]` (all exact-only) in the root
  `Directory.Packages.props`, declared **only** in
  `modules/DearImGui/src/HereticalSolutions.DearImGui` — the smallest project that
  consumes them. `Silk.NET.Maths` remains DearImGui-exclusive; `ImGui.NET` gained a second
  declarer with `HereticalSolutions.VideoPlayer.ImGui`
  (`modules/VideoPlayer.ImGui/src/HereticalSolutions.VideoPlayer.ImGui`, landed
  2026-12-18, owner-approved batch 10 re-run; decision ID assigned at integration — same
  exact `[1.91.6.1]` pin, no new election, empty transitive closure, native `cimgui`
  resolved from the feed; see the VideoPlayer.ImGui note below) and a third with
  `HereticalSolutions.AnimationRetargeting.ImGui`
  (`modules/AnimationRetargeting.ImGui/src/HereticalSolutions.AnimationRetargeting.ImGui`,
  landed 2026-12-20, owner-approved Priority-4 batch PR-1; decision ID assigned at
  integration — same exact `[1.91.6.1]` pin, no new election, empty transitive closure;
  see the AnimationRetargeting.ImGui note below);
  `Silk.NET.SDL` gained a second consumer with `HereticalSolutions.Audio.Drivers.SDL2`
  (2026-12-14 batch 5; same exact pin, same closure — see the Audio.Drivers.SDL2
  section below).
- Sources: <https://github.com/mellinoe/imgui.net> (nuspec `projectUrl`/`repository`
  commit `8e26803be78b344fd68834817905405b3cdffb94`; NuGet package `ImGui.NET`
  1.91.6.1) and <https://github.com/dotnet/Silk.NET> (nuspec `repository` commit
  `94605142f7b7bd6e69c9201e8e721d245c69eb7e`; NuGet packages `Silk.NET.SDL`/
  `Silk.NET.Maths`/`Silk.NET.Core` 2.23.0). Dependency form: NuGet package references,
  runtime (not build-only, not vendored — consumers resolve the packages from the
  configured feed).
- Licenses: **MIT** for all three direct packages — `Silk.NET.SDL`/`Silk.NET.Maths`
  nuspec `<license type="expression">MIT</license>`; the `ImGui.NET` nuspec carries **no**
  license element, so the binding's MIT text was captured from the upstream repository
  LICENSE at the pinned commit ("Copyright (c) 2017 Eric Mellino and ImGui.NET
  contributors") at
  [licenses/ImGui.NET-1.91.6.1-LICENSE.txt](licenses/ImGui.NET-1.91.6.1-LICENSE.txt), and
  the shared Silk.NET MIT text (Ultz Limited + .NET Foundation and Contributors) at
  [licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt) (all indexed
  in [licenses/README.md](licenses/README.md)). The native Dear ImGui that `ImGui.NET`
  bundles is **also MIT** ("Copyright (c) 2014-2024 Omar Cornut",
  `ocornut/imgui` tag `v1.91.6`) at
  [licenses/DearImGui-1.91.6-LICENSE.txt](licenses/DearImGui-1.91.6-LICENSE.txt); the
  bundled Dear ImGui version was verified at runtime as exactly 1.91.6 via
  `ImGui.GetVersion()` (the package metadata records no Dear ImGui revision).
- Transitive inventory (measured on `net10.0` from the committed lock):
  `Silk.NET.Core` 2.23.0 (MIT), `Ultz.Native.SDL` 2.32.10 (**Zlib** — the SDL 2.32.10
  native binaries; exact `libsdl-org/SDL` `release-2.32.10` LICENSE.txt captured at
  [licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt](licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt),
  "Copyright (C) 1997-2025 Sam Lantinga"), `Microsoft.Extensions.DependencyModel` 9.0.9 and
  `Microsoft.DotNet.PlatformAbstractions` 3.1.6 (both MIT; each bundles a `LICENSE.TXT`
  content-identical to the already-evidenced
  [licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt)).
  `ImGui.NET` has **no** transitive dependencies on `net10.0`; `Silk.NET.Maths` resolves
  with no transitive dependencies on `net10.0` (its `Ultz.Bcl.Half` edge belongs to lower
  TFM groups and contributes no assets here).
- Native-binary provenance (no hand-copied binaries — AGENTS.md §5/§6.4): the native
  `cimgui` and `SDL2` binaries arrive only as the declared packages' `runtimes` assets
  (`ImGui.NET` `runtimes/linux-x64/native/libcimgui.so` + win-x64/win-x86 `cimgui.dll`;
  `Ultz.Native.SDL` `runtimes/*/native/SDL2.dll` + `libSDL2-2.0.so`), resolved by
  consumers from the feed. CI native-resolution was verified empirically: the .NET host
  probes `runtimes/<rid>/native/` for P/Invoke and Silk.NET.Core 2.23.0 ships a
  `RuntimesFolderResolver`; a namespace-isolated run with the system SDL2 hidden still
  loaded SDL2 from the package runtimes asset, so the module's headless tests pass in the
  CI image (no system SDL2 installed).
- Local modifications: none. Distributed files: the `HereticalSolutions.DearImGui` package
  conveys only first-party assemblies/XML documentation, the product MIT license, and the
  module README; every third-party package (including the native ones) is a declared/
  resolved dependency, not a conveyed payload. No corresponding-source obligation beyond
  the published NuGet packages; no NOTICE file in the package.
- Version resolution record: the versions are the ones the ledger recorded as candidates
  (`ImGui.NET` 1.91.6.1; `Silk.NET.SDL`/`Maths` 2.23.0; native SDL via `Ultz.Native.SDL`
  2.32.10), resolved and locked exactly as recorded; see
  `docs/migration/third-party-ledger.md` and the module dossier.

**`HereticalSolutions.VideoPlayer.ImGui` — ImGui.NET 1.91.6.1 (second declarer).** The
engine-independent ImGui video-player content package
(`modules/VideoPlayer.ImGui/src/HereticalSolutions.VideoPlayer.ImGui`, landed 2026-12-18,
owner-approved batch 10 re-run) declares `ImGui.NET` exact-pinned `[1.91.6.1]` — the exact
pin the `DearImGui` module introduced (2026-12-14); no new election and no new
`Directory.Packages.props` entry. The measured `net10.0` transitive closure is the same:
`ImGui.NET` 1.91.6.1 contributes **zero** transitive dependencies. The package's only other
runtime dependency is first-party (`HereticalSolutions.VideoPlayer.Interfaces`
`0.1.0-alpha.1`). The package conveys only the first-party assembly/XML documentation, the
product MIT license, and the module README; the native `cimgui` `runtimes` assets arrive
only as the declared package's assets (resolved by consumers from the feed; the DearImGui
native-binary provenance above applies unchanged). No new license text is required (the
`licenses/ImGui.NET-1.91.6.1-LICENSE.txt` and `licenses/DearImGui-1.91.6-LICENSE.txt`
records cover it). The module additionally **restores** the `LibVLCSharp` `[3.9.7.1]`
central pin that the video-player core (batch 9) added and a later merge dropped — a
restoration of the recorded state, not a new election; `LibVLCSharp` is a test-only
transitive reach (via the core project reference in the test project), never part of the
shipped package. See `docs/migration/modules/videoplayer-imgui.md`.

**`HereticalSolutions.AnimationRetargeting.ImGui` — ImGui.NET 1.91.6.1 (third declarer).** The
engine-independent ImGui retargeting-workbench content package
(`modules/AnimationRetargeting.ImGui/src/HereticalSolutions.AnimationRetargeting.ImGui`,
landed 2026-12-20, owner-approved Priority-4 batch PR-1) declares `ImGui.NET`
exact-pinned `[1.91.6.1]` — the exact pin the `DearImGui` module introduced (2026-12-14);
no new election and no new `Directory.Packages.props` entry. The measured `net10.0`
transitive closure is the same: `ImGui.NET` 1.91.6.1 contributes **zero** transitive
dependencies. The package's other runtime dependencies are first-party
(`HereticalSolutions.AnimationRetargeting.Interfaces` +
`HereticalSolutions.AnimationRetargeting` `0.1.0-alpha.1`; the core's own closure —
YamlDotNet, Animation, IK, Math — flows to consumers through the declared core dependency).
The package conveys only the first-party assembly/XML documentation, the product MIT
license, and the module README; the native `cimgui` `runtimes` assets arrive only as the
declared package's assets (resolved by consumers from the feed; the DearImGui
native-binary provenance above applies unchanged). No new license text is required (the
`licenses/ImGui.NET-1.91.6.1-LICENSE.txt` and `licenses/DearImGui-1.91.6-LICENSE.txt`
records cover it). See `docs/migration/modules/animationretargeting-imgui.md`.

### BlockoutBrush — ManifoldNET 1.0.7-alpha (+ libmanifoldc native — linux-x64 tracked, gap resolved 2026-12-18)

- `HereticalSolutions.BlockoutBrush` (landed 2026-12-17, owner-approved batch 9; decision
  ID assigned at integration) is the engine-independent blockout brush level-editing core:
  the plane-defined convex brush kernel, the brush document graph with undo/redo commands,
  the pluggable CSG backends (BSP default; Manifold opt-in), grid snapping, mesh emission
  with Valve-220 UV evaluation, document validation with voxel leak detection, rotating
  document backups, and camera bookmarks. It depends on exactly one third-party runtime
  package, declared exact-only as `ManifoldNET` `[1.0.7-alpha]` in `Directory.Packages.props`
  and in the module project:
  - `ManifoldNET` 1.0.7-alpha (Apache-2.0; the C# P/Invoke binding for the
    elalish/manifold geometry library — manifold 2.5.1 — published from the
    weianweigan/manifold-csharp fork, nuspec records repository commit
    `94bd588a03bf6c22c41c2bf2539b1c980e497b6e`; nuget.org latest/only version; published
    before 2026 and listed). NuGet SHA-256
    `3c6c53c3b8a05637a65b45ad970f928e2bbdfca1e8fa463e9e59e9db790d11de`
    (788,181 bytes; re-verified by download + hash at landing, matching the batch-7
    pre-landing verification).
- **Native gap resolved (batch 10, 2026-12-18; owner-approved "do it, will fix it once it's
  migrated"):** the package ships **win-x64-only** native binaries —
  `runtimes/win-x64/native/manifoldc.dll` + `runtimes/win-x64/native/tbb12.dll`
  (oneTBB 2021.13.0); the feed carries no linux-x64 or macOS native. The batch-9 landing
  recorded the gap as a deferred platform fix (the package, build, and 38 of 43 module tests
  ran without any native; the 5 cross-backend Manifold tests skipped via the module's own
  availability probe — `ManifoldCsgBackend.IsAvailable` catches the missing-native exception
  and reports unavailable, never a fake success). Batch 10 closes the linux-x64 gap with the
  tracked native `lib/manifold/2.5.1/runtimes/linux-x64/native/libmanifoldc.so` (1,402,128
  bytes, sha256 `63052e99cabe24ca7c55dca0ad04b7b1acae7ea4a471031960cb8c0cc9414a4f`) and its
  AGENTS.md §6.4 provenance manifest
  [`lib/manifold/2.5.1/manifest.json`](lib/manifold/2.5.1/manifest.json): built from
  elalish/manifold `d0fb39e8b6964a7fae9bb76f821c5f76b62b6d8d` — the direct parent of the
  binding build commit `94bd588a…` (verified via the GitHub API 2026-12-18), serial/no-TBB —
  with artifact bytes fetched from the Unity source pin and a rebuild verified **byte-identical**
  on the verification host. No resolver was needed (the binding's `DllImport("manifoldc")`
  maps directly to `libmanifoldc.so`); the module test project copies the native next to the
  test assemblies, so all 5 native-gated cross-backend tests now run and pass (43/43, 0
  skipped); linux-x64 consumers deploy the file from `lib/` (next to the application or on the
  loader search path). The native is NOT carried in the package payload. macOS and other
  platform natives remain future candidates. See the dossier §12 addendum.
- License text: the nuspec carries no license element and the package bundles no license
  file. The full Apache-2.0 text is captured from the fork's `LICENSE` at the pinned commit
  ([licenses/ManifoldNET-1.0.7-alpha-LICENSE.txt](licenses/ManifoldNET-1.0.7-alpha-LICENSE.txt),
  sha256 `c71d239df91726fc519c6eb72d318ec65820627232b2f796219e87dcf35d0ab4`); upstream
  elalish/manifold is Apache-2.0 as well (verified via the fork GitHub repo + upstream at
  the pinned commit, per the batch-7 third-party review). The fork has no `NOTICE` file at
  that commit (404), so there are no NOTICE obligations. Apache-2.0 attribution is
  satisfied by the retained license text and the unmodified-package record above; the
  third-party library is consumed unmodified as the published NuGet package (no local
  modifications; the package itself conveys no vendored DLL or native — the tracked
  linux-x64 native lives under `lib/`, not in the package).
- The `net10.0` transitive closure is exactly `ManifoldNET` 1.0.7-alpha: its only nuspec
  dependency `System.Runtime.CompilerServices.Unsafe` (>= 4.4.0) is inbox on `net10.0` and
  is filtered from the restore graph (single-node closure, re-verified by direct restore at
  landing; the committed `packages.lock.json` files are the authoritative record). The
  package ships `lib/net8.0` + `lib/netstandard2.0` managed assemblies (+ XML) and a
  `build/net40` targets file, consumable from `net10.0`.
- Local modifications: none to the third-party package. Distributed files: the
  `HereticalSolutions.BlockoutBrush` package conveys only the first-party assembly and XML
  documentation, the product MIT license, and the module README; `ManifoldNET` is a
  declared/resolved dependency, not a conveyed payload. No corresponding-source obligation
  beyond the published NuGet package and the upstream repositories above.
- See `docs/migration/third-party-ledger.md` ("Accepted BlockoutBrush dependency
  inventory") and the module dossier `docs/migration/modules/blockoutbrush-core.md`
  (§12 for the batch-10 native resolution).

### BlockoutBrush.IO.glTF — SharpGLTF.Core/.Toolkit 1.0.7 (+ SharpGLTF.Runtime 1.0.7 transitive)

- `HereticalSolutions.BlockoutBrush.IO.glTF` (landed 2026-12-18, owner-approved
  "Option 1" — the prerequisite of the BlockoutBrush Unity adapter, A1 chain level 3;
  decision ID assigned at integration) is the engine-independent glTF binary
  (.glb) export layer for the BlockoutBrush family: one mesh per brush, one
  primitive per material group, a dev-material fallback for untagged faces, and a
  Y-up glTF 2.0 container with no axis flip. It depends on exactly two third-party
  runtime packages, declared exact-only as `SharpGLTF.Core` `[1.0.7]` and
  `SharpGLTF.Toolkit` `[1.0.7]` in `Directory.Packages.props` and in the module
  project (the smallest consuming project):
  - `SharpGLTF.Core` 1.0.7 (MIT; the glTF 2.0 schema model and the GLB writer —
    `SharpGLTF.Schema2.ModelRoot.WriteGLB`, the writer the exporter calls on the
    `SceneBuilder.ToGltf2()` result). nuget.org SHA-256
    `2c1ea4aa2a4298a5847714b91e94ccc47fb3600ca5b27dd04ffe664e72b3a819`.
  - `SharpGLTF.Toolkit` 1.0.7 (MIT; the authoring API — `SharpGLTF.Scenes.SceneBuilder`,
    `SharpGLTF.Geometry.MeshBuilder<T>`/`PrimitiveBuilder<T>`,
    `SharpGLTF.Materials.MaterialBuilder`,
    `SharpGLTF.Geometry.VertexTypes.VertexPositionNormal` — every authoring type
    the exporter body names; assembly membership proven by a
    System.Reflection.Metadata probe of the 1.0.7 `net10.0` assets). nuget.org
    SHA-256 `6a2a6853a6ea824bf4421bafed0138a7ed2b2a7e656578f860ba54e1e3353c83`.
  - `SharpGLTF.Runtime` 1.0.7 (MIT) is **not declared**: the body-level census
    (the same metadata probe) found zero directly-consumed Runtime members, and
    it resolves transitively via Toolkit (Toolkit → Runtime → Core). nuget.org
    SHA-256 `9b4ab0cefc04c8b9a2ca3c2903b071f41a3174c7facd0e6f4f802f3c91affbb7`.
    All three hashes re-verified by download at the landing (2026-12-18).
- Version election: the source asmdef precompiled-references
  `SharpGLTF.Core.dll`/`SharpGLTF.Runtime.dll`/`SharpGLTF.Toolkit.dll` with **no
  version artifact at the source pin** (no packages.config, plugin folder, or
  nuspec exists in the source tree; the ledger's 1.0.7 figure is the
  package-metadata observation). Elected: the maintained upstream
  [vpenades/SharpGLTF](https://github.com/vpenades/SharpGLTF) NuGet packages at
  exact 1.0.7 — the latest stable release and the ledger-observed version — as
  the smallest directly-consumed set (owner-approved MIT election 2026-12-18,
  included in the module approval). The upstream commit for 1.0.7 was verified
  via the GitHub API: tag `v1.0.7` resolves to the nuspec-recorded repository
  commit `acbc151e70d65ceb8bec24fa95f0067d0e5ed933`.
- License: MIT — the nuspecs carry `<license type="expression">MIT</license>` +
  licenseUrl `https://licenses.nuget.org/MIT` and bundle no license file; no
  `NOTICE` file exists at the captured commit (404). The exact upstream MIT text
  is captured from the upstream `LICENSE` at that commit ("Copyright (c) 2019
  Vicente Penades"; the nuspec copyright line says 2026):
  [licenses/SharpGLTF-1.0.7-LICENSE.txt](licenses/SharpGLTF-1.0.7-LICENSE.txt)
  (sha256 `5e720094b3423cc2c1aef53325f2b99145d45155e36b81adb9063d18a552e469`,
  1,072 bytes). One capture covers the whole family (all three packages share the
  upstream repository, commit, and license — the DotRecast precedent).
- The `net10.0` transitive closure adds exactly `SharpGLTF.Runtime` 1.0.7 on top
  of the two declared packages (Toolkit → Runtime → Core; the committed
  `packages.lock.json` files are the authoritative record). `SharpGLTF.Core`'s
  `System.Text.Json` 10.0.12 dependency exists only in its `netstandard2.0`/
  `netstandard2.1` groups and is inbox-filtered on `net10.0` — no further
  transitive packages. All three packages ship native `net10.0` asset groups
  (+ XML documentation); no `runtimes`/native assets are involved.
- Local modifications: none to the third-party packages; they are consumed
  unmodified as the published NuGet packages. Distributed files: the
  `HereticalSolutions.BlockoutBrush.IO.glTF` package conveys only the first-party
  assembly and XML documentation, the product MIT license, and the module README;
  the SharpGLTF packages are declared/resolved dependencies, not conveyed
  payloads. No corresponding-source obligation beyond the published NuGet
  packages and the upstream repository above.
- See `docs/migration/third-party-ledger.md` (the SharpGLTF row, flipped to
  LANDED) and the module dossier
  `docs/migration/modules/blockoutbrush-io-gltf.md`.

### Physics.Jolt.Primitives — JoltPhysicsSharp 2.26.0, JoltPhysics.Native 1.3.0

- `HereticalSolutions.Physics.Jolt.Primitives` (landed 2026-12-14, owner-approved batch 5;
  pin bumped 2026-12-18 owner-approved; decision ID assigned at integration) is the
  engine-independent Jolt implementation surface.
  It depends on the already-landed first-party `HereticalSolutions.Physics.Jolt.Interfaces`
  and `HereticalSolutions.Logging.Interfaces` contracts and on exactly one third-party runtime
  dependency, declared exact-only as `JoltPhysicsSharp` `[2.26.0]` in `Directory.Packages.props`
  and in the module project:
  - `JoltPhysicsSharp` 2.26.0 (MIT; upstream
    [amerkoleci/JoltPhysicsSharp](https://github.com/amerkoleci/JoltPhysicsSharp), nuspec
    records repository commit `553cf80e24e4d155b6e78b6c38799527115304d2` — verified to resolve
    in that repository on 2026-12-18; the nuspec carries
    only the SPDX `MIT` expression, so the MIT text was captured from the upstream repository
    at that commit:
    [licenses/JoltPhysicsSharp-2.26.0-LICENSE.txt](licenses/JoltPhysicsSharp-2.26.0-LICENSE.txt),
    "Copyright (c) Amer Koleci and Contributors"; byte-identical to the superseded 2.21.0
    capture, retained as historical landing evidence). Cross-platform managed bindings for the
    Jolt Physics engine. NuGet SHA-256
    `a7c36efbe9714815cfc301b03b53fe1a6c6160da7c342e6e35c4060f12257282` (verified 2026-12-18
    against the local NuGet cache; matches the audit-recorded official hash in
    `docs/unity-coreclr.md` §5).
  - `JoltPhysics.Native` 1.3.0 (transitive via `JoltPhysicsSharp` 2.26.0's
    `JoltPhysics.Native [1.3.0]` dependency — confirmed from the 2.26.0 nuspec on 2026-12-18;
    MIT; official native package of the Jolt
    Physics engine, [amerkoleci/joltc](https://github.com/amerkoleci/joltc)). License text is
    the official package's bundled `LICENSE.MIT.txt`
    ([licenses/JoltPhysics.Native-1.3.0-LICENSE.MIT.txt](licenses/JoltPhysics.Native-1.3.0-LICENSE.MIT.txt),
    "Copyright 2021 Jorrit Rouwe" — the Jolt Physics engine; byte-identical to the superseded
    1.0.10 capture, retained). NuGet SHA-256
    `2b5ff99b027575b78309f109f0f54b1faa41e67591b06b618461cfc75019ca36` (verified 2026-12-18
    against the local NuGet cache; matches the audit-recorded official hash). Provenance gap
    (recorded, not fabricated): the native nuspec records the `amerkoleci/joltc` repository at
    commit `553cf80e24e4d155b6e78b6c38799527115304d2`, but that commit does **not** resolve in
    `amerkoleci/joltc` and the repository carries no tags — the exact native source revision
    for 1.3.0 is unobtainable from the package metadata. Native `joltc`/Jolt
    binaries per RID (`runtimes/linux-x64/native/libjoltc.so`, linux-arm64, osx, win-x64,
    win-arm64, android).
  The `net10.0` transitive closure is exactly `JoltPhysicsSharp` 2.26.0 + `JoltPhysics.Native`
  1.3.0; both MIT. No other third-party runtime package enters this dependency.
- Native-binary provenance (no hand-copied binaries, no tracked `lib/` payload — AGENTS.md
  §6.4 NuGet route): the Unity source project consumed a hand-copied `JoltPhysicsSharp` plugin
  at `Assets/Plugins/JoltPhysicsSharp/netstandard2.1/` (assembly version 2.21.0.0 per its
  `JoltPhysicsSharp.deps.json`, plus `libjoltc.so` and a `JoltPhysics.Native.dll` companion);
  the inventory flagged that family as Hold/rework because the DLL had no compliance manifest.
  This import replaces it with the official NuGet distribution of the same upstream version.
  The source project's `libjoltc.so` is byte-identical to the official `JoltPhysics.Native`
  1.0.10   `runtimes/linux-x64/native/libjoltc.so` (SHA-256
  `aaa46dfdc0fe727e9c4b2d66227e89706ca15e324a72ef9b3c345ba78175661f`), establishing that the
  native engine the source used is exactly the official 1.0.10 payload (historical landing
  evidence for the superseded pin). The source plugin's
  `JoltPhysics.Native.dll` companion assembly (a netstandard2.1 artifact with no counterpart
  in the official package) is not imported. For the 2026-12-18 bump, the official 1.3.0
  linux-x64 `libjoltc.so` payload (SHA-256
  `1accf71dc32c4125c161c989af26d1edac9c8361ad7b3da0ef23b55ec5d43232`) was additionally verified
  byte-identical to the `native/linux-x64/libjoltc.so` carried in `amerkoleci/JoltPhysicsSharp`
  at the nuspec-recorded commit `553cf80e24e4d155b6e78b6c38799527115304d2` (fetched 2026-12-18)
  — the native payload is thereby anchored to a resolvable binding-repository commit even
  though the joltc source revision stays a recorded gap. Native binaries arrive only as the
  declared packages' `runtimes` assets resolved by consumers; native resolution was verified
  empirically (the 2026-12-18 module verification ran the `Physics.Jolt.Queries` native suite
  against the package-resolved 1.3.0 `libjoltc.so` on linux-x64; the landing batch's CI-image
  verification exercised the superseded 1.0.10 payload).
- Known upstream interop defect worked around in-module — workaround RETAINED on the
  2026-12-18 bump (not fixed upstream): `JoltPhysicsSharp` 2.21.0, 2.26.0 (verified
  2026-12-18 by disassembling the official `lib/net10.0/JoltPhysicsSharp.dll` — both collector
  P/Invokes still declare the pointer form), and
  current upstream `main` declare the broadphase collide-shape collector callback as
  `delegate* unmanaged<nint, BodyID*, float>`, but the `joltc` C API passes the body ID **by
  value** (`typedef uint32_t JPH_BodyID;` / `typedef float JPH_CollideShapeBodyCollectorCallback(void*
  context, const JPH_BodyID result);`, confirmed in the current `amerkoleci/joltc`
  `include/joltc.h`). The module's `OverlapBox`/`OverlapSphere` therefore
  declare the two `JPH_BroadPhaseQuery_Collide*` P/Invokes directly with the true ABI
  (`delegate* unmanaged<nint, uint, float>` callback + an `[UnmanagedCallersOnly]` collector)
  instead of the binding's mismatched wrappers; the source's own overlap code carried the same
  latent mismatch and was never exercised (no source tests/query API). The workaround was
  runtime-verified against native 1.0.10 at landing; against native 1.3.0 it is
  **retained pending the owner's runtime verification** (single-frame OverlapBox/OverlapSphere/
  contacts in the Unity proof project — an owner-gated action recorded in the module dossier).
  Full evidence and the runtime verification record are in
  [docs/migration/modules/physics-jolt-primitives.md](docs/migration/modules/physics-jolt-primitives.md).
- Local modifications: none to the third-party packages. Distributed files: the
  `HereticalSolutions.Physics.Jolt.Primitives` package conveys only the first-party assembly
  and XML documentation, the product MIT license, and the module README; every third-party
  package (including the native one) is a declared/resolved dependency, not a conveyed payload.
  No corresponding-source obligation beyond the published NuGet packages; no NOTICE file in
  the package.
- Version resolution record: the landing batch pinned `JoltPhysicsSharp` 2.21.0 (the version
  the Unity source project consumed, per the plugin `deps.json`). The 2026-12-18 owner approval
  bumps the coordinated pin to `JoltPhysicsSharp` `[2.26.0]` + transitive `JoltPhysics.Native`
  1.3.0 — the pairing the Unity 7 alpha project consumed (D-106; reviewed in
  `docs/unity-coreclr.md` §5 and the 2026-12-17 alpha-family audit) — superseding the earlier
  "stay on 2.21.0" gate recorded in the alpha-family dossier. See
  `docs/migration/third-party-ledger.md` and the module dossier.

### Physics.Jolt.Queries — JoltPhysicsSharp 2.26.0, JoltPhysics.Native 1.3.0 (shared pin)

- `HereticalSolutions.Physics.Jolt.Queries` (landed 2026-12-17, owner-approved alpha-family
  batch; pin bumped 2026-12-18 owner-approved; decision ID assigned at integration) is the
  engine-independent query and
  shape-definition surface of the Unity 7 alpha project's standalone Jolt wrapper. It depends
  on exactly one third-party runtime dependency, declared exact-only as `JoltPhysicsSharp`
  `[2.26.0]` in `Directory.Packages.props` and in the module project — the **same landed pin**
  as `Physics.Jolt.Primitives` above (the 2026-12-18 owner approval supersedes the landing
  batch's stay-2.21.0 gate; the alpha wrapper's 2.26.0/1.3.0 pairing (D-106) is now the
  adopted pin). The `net10.0` transitive
  closure is exactly `JoltPhysicsSharp` 2.26.0 + `JoltPhysics.Native` 1.3.0; both MIT; the
  license texts, NuGet hashes, and native-binary provenance are the ones recorded in the
  Physics.Jolt.Primitives section above and
  [docs/migration/modules/physics-jolt-primitives.md](docs/migration/modules/physics-jolt-primitives.md)
  — no new provenance is captured for this consumer. The module has **no first-party
  dependencies** (the audited surface consumes neither `Physics.Jolt.Interfaces` nor
  `Logging.Interfaces`). It does not touch the broadphase `BodyID*` collector defect worked
  around in Physics.Jolt.Primitives (its queries use the NarrowPhaseQuery result-struct
  collector callbacks, a different ABI path); it documents two measured binding behaviors:
  the NarrowPhaseQuery collector overloads used here compile unmodified against 2.26.0 (no
  2.26.0-only API is required), and — re-measured at 2.26.0 during the 2026-12-18 pin bump —
  the binding's `Matrix4x4` marshalling consumes placement matrices in the **System.Numerics
  row-vector convention** (the 3x3 factor's rows are the images of the basis vectors and the
  translation sits in the last row, M41/M42/M43). This is the **opposite** of the convention
  measured at 2.21.0 (columns = images, translation in the last column): `Quaternion.
  CreateFromQuaternion` is now used directly for the rotation factor and `CreateWorldTransform`
  places the translation in the last row; the convention change is pinned by discriminating
  native tests (under the 2.21.0-style composition the rotated-BoxCast contact point and the
  Z-axis capsule-cast fraction fail at 2.26.0; 21/21 pass under the corrected composition —
  full evidence in
  [docs/migration/modules/jolt-physics-alpha.md](docs/migration/modules/jolt-physics-alpha.md)).
  Native binaries arrive only as the declared packages' `runtimes` assets resolved by
  consumers. The package conveys only the first-party assembly and XML documentation, the
  product MIT license, and the module README; every third-party package is a
  declared/resolved dependency, not a conveyed payload.

### Physics.Jolt family — JoltPhysicsSharp 2.30.0 pin bump (supersedes the 2.26.0 entries above)

- The coordinated `JoltPhysicsSharp` pin in `Directory.Packages.props` was bumped
  `[2.26.0]` → `[2.30.0]` on 2026-12-28 with the `Physics.Jolt` non-Unity backend landing
  (owner-directed task: pin 2.30.0 exact). `Physics.Jolt.Primitives` and
  `Physics.Jolt.Queries` ride the same coordinated pin; the new
  `HereticalSolutions.Physics.Jolt` backend module declares the same exact pin.
  - `JoltPhysicsSharp` 2.30.0 (MIT; upstream
    [amerkoleci/JoltPhysicsSharp](https://github.com/amerkoleci/JoltPhysicsSharp), nuspec
    records repository commit `61c9435e9ba0f047c98a803d34b18db420474276` on `main`; the nuspec
    carries only the SPDX `MIT` expression, so the MIT text was captured from the upstream
    repository at that commit:
    [licenses/JoltPhysicsSharp-2.30.0-LICENSE.txt](licenses/JoltPhysicsSharp-2.30.0-LICENSE.txt),
    "Copyright (c) Amer Koleci and Contributors"; byte-identical to the superseded 2.26.0/2.21.0
    captures, retained as historical evidence). NuGet SHA-256
    `45642df298cc59a9bf1dc74061662c99e5651d174498ece47373d517072feb63` (downloaded from the
    nuget.org flat container and hashed 2026-12-28). Ships `lib/net10.0` + `lib/net11.0`
    managed assemblies (+ no license file of its own).
  - `JoltPhysics.Native` 1.4.0 (transitive via `JoltPhysicsSharp` 2.30.0's declared
    `JoltPhysics.Native [1.4.0]` dependency — confirmed from the 2.30.0 nuspec; MIT; the
    official native package of the Jolt Physics engine,
    [amerkoleci/joltc](https://github.com/amerkoleci/joltc)). License text is the official
    package's bundled `LICENSE.MIT.txt`
    ([licenses/JoltPhysics.Native-1.4.0-LICENSE.MIT.txt](licenses/JoltPhysics.Native-1.4.0-LICENSE.MIT.txt),
    "Copyright 2021 Jorrit Rouwe"; byte-identical to the superseded 1.3.0/1.0.10 captures,
    retained). NuGet SHA-256
    `fe87beb08bb36f43260703bd092f63f2a7a36133b175c0e67f400d29ae795312` (downloaded and hashed
    2026-12-28). Native `joltc`/Jolt binaries per RID arrive only as the package's
    `runtimes` assets resolved by consumers; no hand-copied binaries, no tracked `lib/`
    payload (the AGENTS.md §6.4 NuGet route). The exact native source revision for 1.4.0
    remains a recorded provenance gap of the same class as the 1.3.0 entry above.
  - API-compatibility verification (2026-12-28, compiled against the package-resolved
    `lib/net10.0/JoltPhysicsSharp.dll`): the binding changed `PhysicsSystem.Update` to
    `Update(float, int, TempAllocator, JobSystem)` — the new mandatory `TempAllocator`
    parameter (factory methods `TempAllocator.CreateDefault`/`CreateImpl(uint)`/
    `CreateImplWithMallocFallback(uint)`/`CreateMalloc`). `Physics.Jolt.Primitives`
    (`JoltPhysicsEngine` now owns a `TempAllocator.CreateDefault()` instance for the
    simulation lifetime, disposed in `Shutdown`) and the `Physics.Jolt.Queries` native test
    fixture were adapted accordingly; both native suites then passed unchanged against the
    package-resolved 1.4.0 `libjoltc.so` on linux-x64 (Queries 21/21, Primitives 11/11,
    Interfaces 12/12). The broadphase `BodyID*` collector defect documented in the
    Physics.Jolt.Primitives section above was NOT re-verified against 2.30.0; the
    in-module true-ABI workaround stays in place.

### Physics.Jolt family — JoltPhysicsSharp 2.30.0-heretical.1 fork pin (supersedes the 2.30.0 entry above)

- The coordinated `JoltPhysicsSharp` pin in `Directory.Packages.props` was bumped
  `[2.30.0]` → `[2.30.0-heretical.1]` on 2026-12-30 (owner-directed: the trigger-collider work
  for the engine-showcase demo needs the managed `PhysicsSystem.OnContactAdded` /
  `OnContactRemoved` / `OnContactPersisted` / `OnContactValidate` contact events, which the
  published nuget.org 2.30.0 lacks — those events exist only on upstream `main`, added after
  2.30.0 was published without a version bump). `Physics.Jolt.Primitives` rides the pin;
  `Physics.Jolt.Queries` and the `HereticalSolutions.Physics.Jolt` backend module continue to
  resolve the same `JoltPhysicsSharp` package (the fork is API-compatible with 2.30.0 plus the
  managed contact events). The Heretical-Solutions feed is added to `NuGet.config` mapped to
  `JoltPhysicsSharp`.
  - `JoltPhysicsSharp` 2.30.0-heretical.1 (MIT; the Heretical fork
    [Heretical-Solutions/Fork-JoltPhysicsSharp](https://github.com/Heretical-Solutions/Fork-JoltPhysicsSharp),
    reset to upstream [amerkoleci/JoltPhysicsSharp](https://github.com/amerkoleci/JoltPhysicsSharp)
    `main` commit `61c9435e9ba0f047c98a803d34b18db420474276` — the commit carrying the managed
    contact events; the fork's netstandard2.1 port commit was dropped, owner-approved). The
    package was built `net10.0` (SDK 10.0.301; the fork's `global.json` pinned 11.0.100, relaxed
    for the net10.0 build) and published to the Heretical-Solutions GitHub Packages feed; the
    nuspec carries the SPDX `MIT` expression + records the upstream repository commit. The MIT
    text is byte-identical to the superseded 2.30.0/2.26.0/2.21.0 captures
    ([licenses/JoltPhysicsSharp-2.30.0-LICENSE.txt](licenses/JoltPhysicsSharp-2.30.0-LICENSE.txt),
    "Copyright (c) Amer Koleci and Contributors"; retained). Ships `lib/net10.0` (the package
    depends on `JoltPhysics.Native [1.4.0]`, resolved from nuget.org — its linux-x64
    `libjoltc.so` exports the contact-listener symbols `JPH_ContactListener_Create` /
    `JPH_ContactListener_SetProcs` / `JPH_PhysicsSystem_SetContactListener` / `JPH_Body_IsSensor`).
  - `JoltPhysics.Native` 1.4.0 (transitive via the fork's declared dependency — unchanged from
    the 2.30.0 entry above; MIT; "Copyright 2021 Jorrit Rouwe"; the official nuget.org native
    package, no fork). No new native provenance — the fork consumes the same official native.
  - Behavior addition (2026-12-30, owner-authorized): `JoltPhysicsEngine` gains a sensor
    contact-event bridge (`JoltContactEventBridge`) subscribing to the managed
    `PhysicsSystem.OnContactAdded` / `OnContactRemoved` events (keeping JoltPhysicsSharp's
    single native contact listener intact — no listener replacement), bridging them through an
    `MPMCCircularBuffer<JoltContactEvent>` (D-085) and draining on the main thread after each
    step to raise `SensorContactEntered` / `SensorContactExited`. The job system runs
    `numThreads = 4` (owner constraint: at least 4). New public types: `JoltContactEvent`,
    `JoltContactEventKind`. Full evidence in
    [docs/migration/modules/physics-jolt-primitives.md](docs/migration/modules/physics-jolt-primitives.md).

### Audio.Core — MathNet.Numerics 5.0.0, NLayer 1.16.0, NVorbis 0.10.5

- `HereticalSolutions.Audio.Core` (landed 2026-12-14, owner-approved third-party batch;
  decision ID assigned at integration) introduces three new runtime third-party package
  dependencies — the product's fifth, sixth, and seventh: MathNet.Numerics (FFT behind
  `MathNetFFTAnalyzer` via `MathNet.Numerics.IntegralTransforms.Fourier`), NLayer (MP3
  decoding behind `Mp3Decoder` via `NLayer.MpegFile`), and NVorbis (OGG Vorbis decoding
  behind `OggDecoder` via `NVorbis.VorbisReader`). All three are exact-pinned
  (`[5.0.0]`, `[1.16.0]`, `[0.10.5]`, exact-only) in the root `Directory.Packages.props`
  and declared **only** in `modules/Audio.Core/src/HereticalSolutions.Audio.Core` — the
  smallest project that consumes them. No contracts package, core package, or other module
  carries them; the source `Audio.Core.asmdef`'s legacy `Core` umbrella reference is
  excluded (no landed body resolves to it).
- Versions match the Unity source project's bundled packages under
  `Assets/Plugins/NuGet/Packages/` (MathNet.Numerics.5.0.0, NLayer.1.16.0, NVorbis.0.10.5);
  the nuspecs and license files there were verified against the nuget.org-resolved packages
  (identical IDs, versions, license fields, and `netstandard2.0` libraries).
- Dependency form: NuGet package references, runtime (not build-only, not vendored —
  consumers resolve the packages from the configured feed).
- Licenses: all three are MIT (SPDX `MIT`).
  - MathNet.Numerics: nuspec `<license type="expression">MIT</license>` with
    `licenseUrl` <https://licenses.nuget.org/MIT>; nuspec copyright "Copyright Math.NET
    Project". Exact text captured from the upstream `v5.0.0` tag
    (`https://raw.githubusercontent.com/mathnet/mathnet-numerics/v5.0.0/LICENSE.md`,
    "Copyright (c) 2002-2022 Math.NET"; the nuspec carries no repository commit):
    [licenses/MathNet.Numerics-5.0.0-LICENSE.txt](licenses/MathNet.Numerics-5.0.0-LICENSE.txt).
  - NLayer: nuspec `<license type="expression">MIT</license>` with the same `licenseUrl`;
    exact text captured at the nuspec's repository commit
    (`c88b0d8abfa15c1e506106931ea8410170dc6326`,
    `https://raw.githubusercontent.com/naudio/NLayer/c88b0d8abfa15c1e506106931ea8410170dc6326/LICENSE`,
    "Copyright (c) 2018 Mark Heath, Andrew Ward & Contributors"):
    [licenses/NLayer-1.16.0-LICENSE.txt](licenses/NLayer-1.16.0-LICENSE.txt).
  - NVorbis: nuspec `<license type="file">LICENSE</license>` — the package ships its exact
    license file, captured from the distributed package (package-file
    `sha256 08e4ea5ffe20037cea0f34a424fee6722898cee7f85cd23cbf2b72847c2c36f8`,
    "Copyright (c) 2020 Andrew Ward"; the repository copy is stored with LF line endings per
    the repo `text=auto` normalization):
    [licenses/NVorbis-0.10.5-LICENSE.txt](licenses/NVorbis-0.10.5-LICENSE.txt).
  All three are indexed in [licenses/README.md](licenses/README.md).
- Transitive inventory (measured on `net10.0` from the committed lock): **none**.
  MathNet.Numerics's `netstandard2.0` dependency group is empty; NLayer's `netstandard2.0`
  group is empty (its `netstandard1.3` group's `NETStandard.Library` 1.6.1 does not apply on
  `net10.0`); NVorbis declares `System.Memory` 4.5.3 and `System.ValueTuple` 4.5.0 for its
  `netstandard2.0`/`.NETFramework4.5` groups, but both are in-box on `net10.0` and filtered
  out of the NuGet restore graph (absent from the committed `packages.lock.json`).
- Local modifications: none. Distributed files: the `HereticalSolutions.Audio.Core` package
  conveys only first-party assemblies/XML documentation, the product MIT license, and the
  module README; the three packages are declared dependencies, not conveyed payloads. No
  NOTICE file in any package (NVorbis ships its LICENSE; NLayer ships a README; MathNet
  ships none). No corresponding-source obligation beyond the published NuGet packages.

### Audio.Drivers.OpenALSoft — Silk.NET.OpenAL 2.23.0 + Silk.NET.OpenAL.Soft.Native 1.23.1 (OpenAL Soft natives)

- `HereticalSolutions.Audio.Drivers.OpenALSoft` (landed 2026-12-14, owner-approved batch 5;
  decision ID assigned at integration) introduced the runtime third-party package dependency
  `Silk.NET.OpenAL` (OpenAL/ALC bindings behind `OpenALSoftDriver`/`OpenALSoftBuffer`/
  `OpenALSoftVoice` via `AL`/`ALContext`/`Device*`/`Context*`) — the product's eighth runtime
  third-party package dependency at landing, exact-pinned (`[2.23.0]`, exact-only). **Owner
  decision 2026-12-19 (Option A)** adds the second runtime third-party package dependency:
  `Silk.NET.OpenAL.Soft.Native` `[1.23.1]` (exact-only pin in the root `Directory.Packages.props`),
  declared **only** in
  `modules/Audio.Drivers.OpenALSoft/src/HereticalSolutions.Audio.Drivers.OpenALSoft` — the
  smallest project that needs it — mirroring the SDL2 (`Ultz.Native.SDL` via `Silk.NET.SDL`) and
  SteamAudio (`SteamAudio.NET.Natives`) natives-conveyance precedents: the OpenAL Soft natives
  reach consumers as NuGet `runtimes` assets instead of being host-provided-only. No contracts
  package or other module carries either package; the source asmdef's legacy `Core` umbrella
  reference is excluded (no landed body resolves to it). The version family matches the
  `Silk.NET.SDL`/`Silk.NET.Maths` `[2.23.0]` pins already declared for DearImGui.
  `HereticalSolutions.MusicPlayer` still declares `Silk.NET.OpenAL` directly for its own
  OpenALSoft player path (2026-12-17 batch 9) and does **not** declare the natives package —
  that consumer remains host-provided-natives, outside this decision's scope.
- Source: <https://github.com/dotnet/Silk.NET> (NuGet packages `Silk.NET.OpenAL` 2.23.0 and
  `Silk.NET.OpenAL.Soft.Native` 1.23.1). Dependency form: NuGet package references, runtime
  (not build-only, not vendored — consumers resolve the packages from the configured feed).
- Bindings license: **MIT** (SPDX `MIT`), nuspec `<license type="expression">MIT</license>` with
  `licenseUrl` <https://licenses.nuget.org/MIT> (verified from the package). The exact text
  is the already-captured shared Silk.NET family text (upstream `LICENSE.md` at repository
  commit `94605142f7b7bd6e69c9201e8e721d245c69eb7e`, "Copyright (c) 2019-2020 Ultz Limited;
  Copyright (c) 2021- .NET Foundation and Contributors"):
  [licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt) (already
  indexed in [licenses/README.md](licenses/README.md); the index row covers Silk.NET.OpenAL
  as well).
- Natives license: nuspec **`LGPL-2.0-or-later`** (SPDX expression + licenseUrl
  <https://licenses.nuget.org/LGPL-2.0-or-later>; `requireLicenseAcceptance: true`); the package
  **bundles no license file** (payload: README, icon, net461 targets file, runtimes assets).
  Upstream is `kcat/openal-soft`; the nupkg records **no commit** — the packaged version was
  verified from the binaries themselves: the linux-x64 `libopenal.so` embeds `ALSOFT 1.23.1`,
  matching upstream tag `1.23.1` = commit
  `d3875f333fb6abe2f39d82caca329414871ae53b`. Captured text: the upstream `COPYING` at that
  tag — the GNU Library General Public License v2 (437 lines):
  [licenses/OpenALSoft-1.23.1-LICENSE.txt](licenses/OpenALSoft-1.23.1-LICENSE.txt)
   (sha256 `d808ce217e5b611854da622b57ec29fe545584c48bc5352fae72a4b6e5074a15`). The
   "or (at your option) any later version" option underlying the `LGPL-2.0-or-later` expression
   appears in the per-file headers of the **43 library files** under `al/ alc/ core/ common/
   router/`, which read "GNU Library General Public License … either version 2 of the License,
   or (at your option) any later version" (exemplar `al/buffer.cpp:5-7`; all 43 verified to
   carry the or-later clause). `COPYING` §13 provides the upgrade mechanism ("If the Library
   specifies a version number of this License which applies to it and 'any later version', you
   have the option of following the terms and conditions either of that version or of any later
   version published by the Free Software Foundation"); the or-later **election** is made in the
   per-file headers, not in `COPYING` itself.
- **Per-file license mix — qualified-review item, no legal conclusion rendered here.** Upstream
  OpenAL Soft 1.23.1 is not single-licensed at file granularity; verified from the upstream tree
  at the recorded commit: **Apache-2.0** `alc/backends/opensl.cpp` (Copyright (C) 2011 The
  Android Open Source Project — the Android-only backend, not compiled into any conveyed RID,
  since the package has no `android-*` assets); **MIT-style** ("Permission is hereby granted…")
  `core/bs2b.cpp`/`core/bs2b.h`, `core/rtkit.cpp`/`core/rtkit.h`, `utils/uhjencoder.cpp`,
  `utils/uhjdecoder.cpp`, `utils/openal-info.c`, and `examples/*` — `core/bs2b`/`core/rtkit`
  are library-compiled (CMakeLists); **BSD-3-Clause** `alc/effects/compressor.cpp` +
  `alc/effects/vmorpher.cpp` (Anis A. Hireche, Spherical-Harmonic-Transform derived —
  library-compiled), `utils/getopt.c` (UCAR Regents — makemhr tool only), plus the top-level
  `BSD-3Clause` aggregate file (Archontis Politis 2015, Anis A. Hireche 2019, Christopher
  Robinson 2019: "Portions of this software are licensed under the BSD 3-Clause license");
  **GPL-2.0-or-later (tools only, not compiled into any conveyed RID)**
  `utils/makemhr/makemhr.cpp`, `utils/makemhr/loaddef.cpp`, `utils/makemhr/loadsofa.cpp`,
  `utils/sofa-info.cpp`, `utils/sofa-support.cpp` — GNU GPL v2-or-later tool targets
  (`add_executable`/`STATIC EXCLUDE_FROM_ALL`, upstream `CMakeLists.txt:1599-1634`); no
  GPL-2.0-or-later code is compiled into the conveyed `libopenal.so`/`soft_oal.dll`/
  `libopenal.dylib`, so the conveyed-payload posture is unchanged. The Khronos-licensed
  `include/AL/*.h` headers are not distributed (the package conveys
  binaries only). A qualified reviewer must verify: which per-file notices attach to the
  conveyed binaries per RID; whether the LGPL v2 §4/§5 dynamic-linking posture (reverse
  engineering for debugging modifications, relinkability, license and source-availability
  provisions) is satisfied by the P/Invoke-into-shared-library integration (the driver's own
  `Info.Description` calls this "LGPL dynamic"); attribution/notice reproduction for the
  BSD/MIT/Apache components inside the conveyed binaries; and the
  `requireLicenseAcceptance: true` flag's interaction with downstream consumption. These are
  recorded as pending owner actions in the module dossier.
- Natives package provenance: nupkg sha256
  `fcba1d070364f3d6d756dc80e94d52c2f42754109aa75681333747ab581463ea` (4,181,636 bytes);
  published sha512 (base64 — NuGet catalog `packageHash`, blob `x-ms-meta-SHA512`, the cache
  `.sha512` file, and the value computed over the downloaded blob all agree)
  `u55ksSx3QGUah6tCjjQFca3rTDzf487RGD0U5HwTfegFxWVg7uHhzgSHLPFmavr0nvY5wLlyHaj3sgBJewCGmg==`.
  The committed `packages.lock.json` contentHash (`gZIbksInoi…`) is the hash NuGet records for
  the version and differs from the served blob's sha512 — the same pattern as every existing
  Silk.NET/native lock in this repository. Zero transitive dependencies (empty
  net461/netstandard2.0 nuspec dependency groups). The linux-x64 `libopenal.so` asset sha256
  is `7162b88c6c1fea862746f688ee0a9267a72033f5ea5b82af74d304ec5061a1dc`.
- Conveyed natives (8 RIDs, file names matching the binding's P/Invoke literals):
  linux-arm/arm64/x64 `libopenal.so`, osx-arm64/x64 `libopenal.dylib`, win-arm64/x64/x86
  `soft_oal.dll`. **No `android-*` RID exists** — the driver's `Info.SupportedPlatforms`
  claims Android: a platform-claim gap of the same class as ResonanceAudio's recorded
  platformGap (Android consumers must host-provide the native; recorded, not fixed — the
  source `Info` is not modified by this decision).
- **Version skew (recorded honestly):** the `Silk.NET.OpenAL` 2.23.0 bindings were generated
  against **OpenAL Soft 1.24.3** headers (dotnet/Silk.NET `v2.23.0` release notes, published
  2026-01-22; the package published 2026-01-23), while the newest `Silk.NET.OpenAL.Soft.Native`
  is **1.23.1** (published 2024-04-23 — the package has no newer version; upstream has not
  republished natives for 1.24.x). Smoke-tested on this host with a throwaway harness (evidence
  in the module verification document): the 2.23.0 bindings load and drive the package's exact
  linux-x64 bytes — `AL.GetApi()`/`ALContext.GetApi()`, `alc.OpenDevice(null)`,
  `alc.CreateContext`, `MakeContextCurrent`, and the `AL_SOFT_source_spatialize`/`AL_EXT_float32`
  extension probes all succeed against the conveyed 1.23.1 binary; the module's integration
  fixtures additionally exercise the driver's full call surface on this host (whose system
  OpenAL Soft is also 1.23.1). Resolution-order finding: on Linux hosts with a system OpenAL
  Soft the binding resolves the system soname `libopenal.so.1` first, so the package's
  `libopenal.so` asset is used only where no system soname exists — conveying the native does
  not guarantee the bundled binary is the one loaded. Full 1.24.3-header-vs-1.23.1-binary
  behavioral parity across all RIDs remains a verification item, not a verified claim.
- Transitive inventory (measured on `net10.0` from the committed locks and a clean consumer):
  `Silk.NET.Core` 2.23.0 (MIT, same family text), which pulls
  `Microsoft.Extensions.DependencyModel` 9.0.9 and `Microsoft.DotNet.PlatformAbstractions`
  3.1.6 (both MIT, bundled `LICENSE.TXT` content-identical to the already-evidenced
  `licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt` — the same pair DearImGui's
  `Silk.NET.Core` resolves). `System.Buffers` 4.6.1 and `System.Numerics.Vectors` 4.6.1,
  declared by `Silk.NET.OpenAL` for lower TFMs, are in-box on `net10.0` and filtered out of
  the restore graph (absent from the committed `packages.lock.json`). `Silk.NET.OpenAL.Soft.Native`
  1.23.1 adds no transitive dependencies. The first-party `HereticalSolutions.Audio.Core` edge
  additionally resolves MathNet.Numerics/NLayer/NVorbis (above); their notices are conveyed by
  the Audio.Core package.
- Local modifications: none. Distribution: the `HereticalSolutions.Audio.Drivers.OpenALSoft`
  package conveys only first-party assemblies/XML documentation, the product MIT license, and
  the module README — **no native in the package payload** (`eng/inspect-package.py` forbids
  `runtimes/` and native extensions; re-verified after this change). Consumers receive the
  OpenAL Soft natives through the `Silk.NET.OpenAL.Soft.Native` dependency's `runtimes/`
  assets for their RID — identical to SDL2/SteamAudio. Where no native resolves for a RID (e.g.
  android) or no audio device is present, the driver degrades gracefully (`Initialize` catches
  the loader failure, logs, and returns `false` — pinned by tests). With the natives now
  conveyed, the source's `Info.IsBundled = true` claim is accurate for the eight conveyed RIDs
  in the closure sense (the natives arrive through the declared dependency graph, as with the
  SDL2 driver); the Android platform claim remains unsupported by a conveyed RID. No NOTICE
  file in any package; no corresponding-source obligation beyond the published NuGet packages
  and upstream source availability at the recorded commit. Full evidence and pending owner
  actions in the module dossier
  ([docs/migration/modules/audio-drivers-openalsoft.md](docs/migration/modules/audio-drivers-openalsoft.md)).

### Audio.Drivers.SDL2 — Silk.NET.SDL 2.23.0 (second consumer; no new dependency)

- `HereticalSolutions.Audio.Drivers.SDL2` (landed 2026-12-14, owner-approved batch 5;
  decision ID assigned at integration) is the **second consumer of `Silk.NET.SDL`
  `[2.23.0]`**: the SDL2 audio driver calls `Silk.NET.SDL.Sdl.GetApi()` and the
  `AudioSpec`/`QueueAudio`/device-enumeration surface directly. The version was already
  exact-pinned in the root `Directory.Packages.props` for DearImGui, so **no new pin was
  added**; the package is declared in `modules/DearImGui/src/HereticalSolutions.DearImGui`
  and `modules/Audio.Drivers.SDL2/src/HereticalSolutions.Audio.Drivers.SDL2` — the two
  smallest projects that consume it. `Silk.NET.Maths` remains DearImGui-exclusive and
  `ImGui.NET` is not consumed here (its second declarer is
  `HereticalSolutions.VideoPlayer.ImGui` — see the DearImGui section above): the SDL2
  driver's vector math uses BCL `System.Numerics`, so
  `Silk.NET.Maths` rides in only as a transitive of `Silk.NET.SDL` here.
- Dependency form: NuGet package reference, runtime (not build-only, not vendored —
  consumers resolve the packages from the configured feed). Licensing/provenance are
  unchanged from the DearImGui section above: MIT
  ([licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt)); the
  native SDL2 binaries arrive only via the transitive `Ultz.Native.SDL` 2.32.10
  (`Zlib`;
  [licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt](licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt))
  `runtimes` assets. No new license capture was needed — the identical dependency set was
  already evidenced for DearImGui.
- Transitive closure (measured on `net10.0` from the clean ad-hoc consumer's
  `project.assets.json`): `Silk.NET.Core` 2.23.0 (MIT), `Silk.NET.Maths` 2.23.0 (MIT),
  `Ultz.Native.SDL` 2.32.10 (Zlib), `Microsoft.Extensions.DependencyModel` 9.0.9 (MIT),
  `Microsoft.DotNet.PlatformAbstractions` 3.1.6 (MIT) — identical to the DearImGui-measured
  set. The full consumer closure additionally carries the three first-party dependencies
  (`HereticalSolutions.Audio.Interfaces`, `HereticalSolutions.Audio.Core`,
  `HereticalSolutions.Logging.Interfaces`, all `0.1.0-alpha.1`) and, through Audio.Core,
  the already-evidenced decoder packages (`MathNet.Numerics` 5.0.0, `NLayer` 1.16.0,
  `NVorbis` 0.10.5): 13 packages total.
- Local modifications: none affecting behavior (one comment-only XML escape in
  `SDL2Voice.cs`'s doc summary — see the module dossier). Distributed files: the
  `HereticalSolutions.Audio.Drivers.SDL2` package conveys only first-party

### InputManagement.Silk — Silk.NET.SDL 2.23.0 (third consumer; no new dependency)

- `HereticalSolutions.InputManagement.Silk` (landed 2026-12-16, owner-approved batch 6;
  decision ID assigned at integration) is the **third consumer of `Silk.NET.SDL`
  `[2.23.0]`**: the engine-free SDL input backend calls `Silk.NET.SDL.Sdl.GetApi()` and the
  gamepad/joystick/keyboard event surface (`GameController*`, `Joystick*`, `KeyCode`,
  `GameControllerButton`/`Axis`, `SensorType`, event polling) directly. The version was
  already exact-pinned in the root `Directory.Packages.props` for DearImGui, so **no new pin
  was added**; the package is declared in
  `modules/InputManagement.Silk/src/HereticalSolutions.InputManagement.Silk` — the smallest
  project that consumes it. `Silk.NET.Maths` remains DearImGui-exclusive and `ImGui.NET`
  is not consumed here (its second declarer is `HereticalSolutions.VideoPlayer.ImGui` —
  see the DearImGui section above): the input backend's vector math uses BCL
  `System.Numerics`, so `Silk.NET.Maths` rides in only as a transitive of `Silk.NET.SDL`
  here.
- Dependency form: NuGet package reference, runtime (not build-only, not vendored —
  consumers resolve the package from the configured feed). Licensing/provenance are unchanged
  from the DearImGui section above: MIT
  ([licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt)); the native
  SDL2 binaries arrive only via the transitive `Ultz.Native.SDL` 2.32.10 (`Zlib`;
  [licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt](licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt))
  `runtimes` assets. No new license capture was needed — the identical dependency set was
  already evidenced for DearImGui.
- Transitive closure (measured on `net10.0` from the committed lock): `Silk.NET.Core` 2.23.0
  (MIT), `Silk.NET.Maths` 2.23.0 (MIT), `Ultz.Native.SDL` 2.32.10 (Zlib),
  `Microsoft.Extensions.DependencyModel` 9.0.9 (MIT), `Microsoft.DotNet.PlatformAbstractions`
  3.1.6 (MIT) — identical to the DearImGui-measured set. The first-party edges are
  `HereticalSolutions.InputManagement`, `HereticalSolutions.InputManagement.Interfaces`, and
  `HereticalSolutions.Logging.Interfaces`, all `0.1.0-alpha.1`. Native-binary provenance is
  the DearImGui/Audio.Drivers.SDL2 pattern: no hand-copied binaries, no tracked `lib/`
  payload — SDL2 arrives only as the declared packages' `runtimes` assets resolved by
  consumers (verified empirically: the authored headless lifecycle test loads SDL2 from the
  package runtimes asset in this repository's test environment).
- Local modifications: none affecting behavior beyond the recorded D-015/D-049 generation-
  suffix and documentation rewrites (see the module dossier). Distributed files: the
  `HereticalSolutions.InputManagement.Silk` package conveys only first-party assemblies/XML,
  the MIT license, and the module README; every third-party package is a declared/resolved
  dependency, not a conveyed payload.

### SilkNETExtensions.Linux — Silk.NET.Core 2.23.0 (direct) + Silk.NET.SDL 2.23.0

> **Removed 2026-12-25.** This module was removed from the product. The proxy
> loader was a workaround for Unity's old Mono runtime; Unity 7 CoreCLR uses
> .NET 10 with proper native library support, and the migrated DearImGui path
> uses the standard `Sdl.GetApi()` without the proxy loader. The published
> package `HereticalSolutions.SilkNETExtensions.Linux` 0.1.0-alpha.1 remains
> on the public feed (immutable). The Silk.NET dependency set below is still
> consumed by the DearImGui module.

- `HereticalSolutions.SilkNETExtensions.Linux` (landed 2026-12-14, owner-approved
  2026-12-14 batch 5; decision ID assigned at integration) introduces **no new third-party
  package**: it consumes the already-landed Silk.NET dependency set. `Silk.NET.Core` 2.23.0
  is promoted from transitive (via `Silk.NET.SDL`, DearImGui batch) to an **exact-pinned
  direct declaration** in the root `Directory.Packages.props`, because the module's source
  uses `Silk.NET.Core.Loader` (`LibraryLoader`, `UnmanagedLibrary`, `PathResolver`) and
  `Silk.NET.Core.Contexts` (`INativeContext`, `DefaultNativeContext`) types directly.
  `Silk.NET.SDL` `[2.23.0]` was already pinned for DearImGui and is declared here as well
  (the module consumes the `Sdl` facade and reflects over its internal
  `SDLLibraryNameContainer`). Both package references are declared **only** in
  `modules/SilkNETExtensions.Linux/src/HereticalSolutions.SilkNETExtensions.Linux`.
- Licenses: **MIT** for both packages — the same shared Silk.NET MIT text already captured
  for the DearImGui batch at
  [licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt) (nuspec
  `repository` commit `94605142f7b7bd6e69c9201e8e721d245c69eb7e`,
  <https://github.com/dotnet/Silk.NET>). **No new license capture was required**; the
  existing evidence covers `Silk.NET.Core` explicitly.
- Transitive inventory (measured on `net10.0` from the committed lock): `Silk.NET.Core`
  resolves `Microsoft.DotNet.PlatformAbstractions` 3.1.6 and
  `Microsoft.Extensions.DependencyModel` 9.0.9 (both MIT, already evidenced via
  [licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt));
  `Silk.NET.SDL` resolves `Silk.NET.Maths` 2.23.0 (MIT, same text) and `Ultz.Native.SDL`
  2.32.10 (**Zlib**, SDL 2.32.10 native binaries, already evidenced at
  [licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt](licenses/Ultz.Native.SDL-2.32.10-LICENSE.txt))
  — the identical closure the DearImGui lock already records; this module conveys no new
  native payload.
- Local modifications: none. Distributed files: the
  `HereticalSolutions.SilkNETExtensions.Linux` package conveys only first-party
  assemblies/XML documentation, the product MIT license, and the module README; every
  third-party package is a declared/resolved dependency, not a conveyed payload. No
  corresponding-source obligation beyond the published NuGet packages.

### Audio.Drivers.SoLoud — Sharploud 2020.2.7 + SoLoud native (linux-x64 fork build)

- `HereticalSolutions.Audio.Drivers.SoLoud` (landed 2026-12-14, owner-approved 2026-12-14
  batch 5; decision ID assigned at integration) introduces one new runtime third-party package
  dependency — the product's **second native-bearing runtime dependency set**: Sharploud (the
  managed SoLoud bindings behind `global::SoLoud.Soloud`/`Wav`/`WavStream`/`SoloudObject` used
  by every driver surface), exact-pinned (`[2020.2.7]`, exact-only) in the root
  `Directory.Packages.props` and declared **only** in
  `modules/Audio.Drivers.SoLoud/src/HereticalSolutions.Audio.Drivers.SoLoud` — the smallest
  project that consumes them. No contracts package, core package, or other module carries it;
  the source `Audio.Drivers.SoLoud.asmdef`'s legacy `Core` umbrella reference is excluded (no
  landed body resolves to it).
- Source: <https://github.com/dungeonneko/Sharploud> (nuspec `projectUrl`; NuGet package
  `Sharploud` 2020.2.7). Dependency form: NuGet package reference, runtime (not build-only, not
  vendored — consumers resolve the package from the configured feed).
- License: **MIT** (SPDX `MIT`). nuspec `<license type="expression">MIT</license>` with
  `licenseUrl` <https://licenses.nuget.org/MIT>; upstream repository license at commit
  `751b0d19eb219f84465e26d4b4232dd1cb408d9c` ("Copyright (c) 2024 dungeonneko"):
  [licenses/Sharploud-2020.2.7-LICENSE.txt](licenses/Sharploud-2020.2.7-LICENSE.txt).
- The package also bundles a Windows x64 native `soloud_x64.dll` as a `lib/netstandard2.1`
  asset (package-file sha256 `56854d5ebc3064b6a2ca2cdf055e6517ebf0267c2baa89d923ae2017a4660b06`;
  nupkg sha256 `be95414a8dba115a8e0db6773401cb96fa216a1b37eddf084c70c331cc509ed2`). That
  native is SoLoud-derived and retains SoLoud's zlib/libpng license within the MIT-declared
  package (SoLoud's license requires no attribution in binary form); its exact build provenance
  is the package author's and is not documented upstream — recorded as package content.
  Windows consumers receive it transitively through the dependency graph.
- The genuine package contains **no Linux native** (verified against nuget.org during the
  migration: no `runtimes` assets — only the two `lib/netstandard2.1` DLLs, the nuspec, and the
  signature). The linux-x64 native is therefore tracked in this repository at
  `lib/soloud/2020.02/runtimes/linux-x64/native/libsoloud_x64.so` (sha256
  `279703a6238d1145723a8f16b44fc28c0926eb9352c5f10ea44366a9ece8a309`), a Heretical fork build
  of SoLoud: upstream <https://github.com/jarikomppa/soloud> (zlib/libpng, "SoLoud audio
  engine, Copyright (c) 2013-2018 Jari Komppa") at fork mirror
  <https://github.com/Heretical-Solutions/Fork-soloud> commit
  `e82fd32c1f62183922f08c14c814a02b58db1873`; full C API build, WITH_MINIAUDIO backend,
  stb_vorbis in, openmpt stubbed/excluded, GCC 13.3.0 (Ubuntu 13.3.0-6ubuntu2~24.04.1).
  Exact license text: [licenses/SoLoud-2020.02-LICENSE.txt](licenses/SoLoud-2020.02-LICENSE.txt).
  Full provenance record: `lib/soloud/2020.02/manifest.json`. The file is byte-identical to the
  Unity source project's `Assets/Scripts/Framework/Spatial audio.Unity/Plugins/soloud_x64.so`
  at the migration pin, renamed to the .NET loader convention.
- The build statically incorporates upstream's permissive third-party components per the SoLoud
  LICENSE (miniaudio backend, stb_vorbis; openmpt excluded): SoLoud's license states these are
  "all extremely liberal; no attribution in binary form is required."
- Distribution: the `HereticalSolutions.Audio.Drivers.SoLoud` package conveys only the
  first-party assembly/XML documentation, the product MIT license, and the module README — no
  native binary (module-package inspection policy forbids `runtimes/` and native payloads).
  linux-x64 consumers deploy `libsoloud_x64.so` from `lib/` next to the application or on the
  loader search path; where absent, the driver degrades cleanly (`Initialize` returns false).
- Transitive inventory (measured on `net10.0` from the committed lock): **none** — Sharploud's
  `netstandard2.1` dependency group is empty.
- No NOTICE file in the Sharploud package. No corresponding-source obligation beyond the
  published NuGet package and the fork-build provenance record above.

### Audio.Drivers.SteamAudio — SteamAudio.NET 4.6.1 + SteamAudio.NET.Natives 4.6.1 (Steam Audio/phonon natives)

- `HereticalSolutions.Audio.Drivers.SteamAudio` (landed 2026-12-17, owner-approved 2026-12-17
  batch 9, SteamAudio third-party approved; decision ID assigned at integration) introduces
  two new runtime third-party package dependencies — the product's third native-bearing runtime
  dependency set after DearImGui (ImGui.NET/SDL2) and SoLoud (Sharploud): the SteamAudio.NET
  bindings (the `SteamAudio.IPL.*` surface every driver/voice surface P/Invokes through) and
  SteamAudio.NET.Natives (Valve's Steam Audio/phonon native binaries), both exact-pinned
  (`[4.6.1]`, exact-only) in the root `Directory.Packages.props` and declared **only** in
  `modules/Audio.Drivers.SteamAudio/src/HereticalSolutions.Audio.Drivers.SteamAudio` — the
  smallest project that consumes them. No contracts package, core package, or other module
  carries them; the source `Audio.Drivers.SteamAudio.asmdef`'s legacy `Core` umbrella reference
  is excluded (no landed body resolves to it).
- Source: <https://github.com/Mirsario/SteamAudio.NET> (both packages' `projectUrl`/`repository`;
  NuGet packages `SteamAudio.NET` 4.6.1 and `SteamAudio.NET.Natives` 4.6.1). Dependency form:
  NuGet package references, runtime (not build-only, not vendored — consumers resolve the
  packages from the configured feed).
- Bindings license: **MIT** (SPDX `MIT`). The package's bundled `LICENSE.md`
  ("SteamAudio.NET (Bindings) License", "Copyright (c) 2025 Mirsario & Contributors"; nuspec
  `license type="file"`):
  [licenses/SteamAudio.NET-4.6.1-LICENSE.txt](licenses/SteamAudio.NET-4.6.1-LICENSE.txt)
  (sha256 `4d46afa46b9f7f4de1526d9b7f097bb400e237dab5fd732a9b540352f0e80c75`). Upstream
  repository at nuspec commit `7eacc10df9914d3186bc83952e8d90d31e26ea68`; nupkg sha256
  `180de2860c2aeeaf1093770b3998860e2b58b9f8d8f3e5ba016033463a027f25` (58,540 bytes); zero
  transitive dependencies.
- The source Unity project's Steam Audio binding was **untracked at the migration pin** (no
  `com.valvesoftware.steamaudio` entry in the source `Packages/manifest.json`; no binding DLL or
  phonon native in the tracked tree): the source files' `using SteamAudio` resolved against an
  untracked local binding. The maintained upstream NuGet binding was verified member-by-member
  by reflection against the 6 imported source files (every `IPL` method, signature,
  `in`/`out`/`ref` direction, field/property, enum value, and the `IntPtr` `AudioBuffer.Data`
  cast present and type-compatible) and the byte-identical import compiles unmodified against
  it — the substitute provenance is recorded in the module dossier.
- Natives license: **Apache-2.0 plus the permissive bundled-component closure** (Valve Software's
  Steam Audio License). The natives package's bundled `LICENSE.md` is the complete closure
  document — the Apache-2.0 text titled "Valve Software's Steam Audio License" followed by the
  licenses of every bundled component — and is content-identical (after line-ending normalization;
  the package stores CRLF, this repository normalizes text to LF) to the repository's
  `LICENSE.Natives.md` at the pinned commit:
  [licenses/SteamAudio.NET.Natives-4.6.1-LICENSE.txt](licenses/SteamAudio.NET.Natives-4.6.1-LICENSE.txt)
  (sha256 `af2d38f98486ed5bde7fc6690792978066337e471e83693a3db77847251c2a10`). Upstream
  `ValveSoftware/steam-audio` is Apache-2.0 (GitHub license API). The natives package's
  repository commit is `6a8d3da22a4a5b202f338cc34909d38f867ad057`; nupkg sha256
  `50322d2fa5e561c46217f4e778486bb2df3c4ff1ef57793205b2de2311f00b72` (108,318,938 bytes); zero
  transitive dependencies.
- The conveyed natives (phonon binaries for linux-x64/x86, win-x64/x86, osx-universal, and
  android armv7/armv8/x64/x86) are the package author's redistribution of Valve's official
  Steam Audio 4.6.1 natives; the exact upstream build provenance is the package author's/Valve's
  and is not documented upstream — recorded as package content with hashes, the same disclosure
  class as the SoLoud Windows native inside Sharploud. linux-x64 `libphonon.so`: sha256
  `a2681a885655bb9c75d5d28b4e2ac2a2600bb3382a3aad1e17ac0cfc5ec5b4d2` (20,858,832 bytes).
- The natives bundle permissive third-party components whose exact licenses are the second half
  of that same captured file (the package's bundled `LICENSE.md` IS the closure document): Valve Steam Audio
  (Apache-2.0), Intel Integrated Performance Primitives (Intel Simplified Software License —
  binary-form redistribution), FFTS (BSD-style), PFFFT (UCAR-style BSD), MySOFA (BSD-style),
  Intel Embree (Apache-2.0), AMD RadeonRays (MIT), AMD TrueAudio Next (MIT; conveyed only to
  win-x64 alongside `TrueAudioNext.dll`/`GPUUtilities.dll`), CIPIC HRTF Database (UCAR Regents
  style — the built-in SADIE II data; redistribution with notice permitted, notice captured),
  and the Google Spherical Harmonics Library (Apache-2.0). All permissive; no blocking
  distribution concern.
- The bindings declare every P/Invoke against the hard-coded Windows name `phonon.dll`; the
  module ships an authored internal `SteamAudioNativeResolver` mapping that name to the
  extension-less `phonon` on non-Windows platforms so the package's `libphonon.so`/
  `libphonon.dylib` runtimes assets resolve (default Unix probing cannot reach them from
  `phonon.dll` — verified empirically during the migration). Where no native ships for the RID,
  the load fails with `DllNotFoundException`, which `Initialize` catches for clean
  driver-inactive degradation.
- Distribution: the `HereticalSolutions.Audio.Drivers.SteamAudio` package conveys only the
  first-party assembly/XML documentation, the product MIT license, and the module README — no
  native binary (module-package inspection policy forbids `runtimes/` and native payloads).
  Consumers receive the phonon natives through the `SteamAudio.NET.Natives` dependency's
  `runtimes/` assets for their RID and the SDL2 sink natives through `Silk.NET.SDL`'s
  `Ultz.Native.SDL` assets; where a native or an audio device is absent, the driver degrades
  cleanly (`Initialize` returns false).
- `Silk.NET.SDL` `[2.23.0]` is the driver's SDL2 sink binding — the same exact pin already
  conveyed for DearImGui, Audio.Drivers.SDL2, and InputManagement.Silk (see those sections; no
  new license capture). Its closure (`Silk.NET.Core`/`Silk.NET.Maths` 2.23.0, `Ultz.Native.SDL`
  2.32.10, `Microsoft.Extensions.DependencyModel` 9.0.9, `Microsoft.DotNet.PlatformAbstractions`
  3.1.6) is already inventoried above.
- Transitive inventory (measured on `net10.0` from the committed lock): `SteamAudio.NET` and
  `SteamAudio.NET.Natives` contribute **none** (empty `netstandard2.0` dependency groups); the
  Silk.NET.SDL closure is as listed above.
- No NOTICE file in either SteamAudio package. Apache-2.0 conveyance obligations (license text +
  NOTICE preservation) are met by the captured texts above; the Intel Simplified, BSD/UCAR-style,
  and CIPIC component licenses are binary-form/permissive with notices captured in the natives
  license text above.

### Audio.Drivers.ResonanceAudio.Frozen — Silk.NET.SDL 2.23.0 (fifth consumer; no new dependency) + Resonance Audio fork-built native (tracked linux-x64)

- `HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen` (landed 2026-12-18, owner-approved
  batch 10; decision ID assigned at integration) adds **no new NuGet pin**: it is the **fifth
  consumer of `Silk.NET.SDL` `[2.23.0]`** (after DearImGui, Audio.Drivers.SDL2,
  InputManagement.Silk, and Audio.Drivers.SteamAudio) — the driver's private SDL2 output sink
  calls the `Sdl.GetApi()`/`AudioSpec`/`OpenAudioDevice`/`QueueAudio` surface directly. The pin
  was already exact in the root `Directory.Packages.props`; the package is declared in
  `modules/Audio.Drivers.ResonanceAudio.Frozen/src/HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen`
  — the smallest project that consumes it. Its transitive closure
  (`Silk.NET.Core` 2.23.0, `Silk.NET.Maths` 2.23.0, `Ultz.Native.SDL` 2.32.10 — MIT/Zlib) is
  identical to the recorded DearImGui/SDL2/SteamAudio set; the native SDL2 binaries arrive only
  via the `Ultz.Native.SDL` `runtimes` assets. Licensing/provenance unchanged from the DearImGui
  section ([licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt)); no new
  license capture.
- The driver's defining runtime dependency is the **fork-built Resonance Audio native**
  (`libresonanceaudio.so`, linux-x64), consumed through the driver's own thin-C-wrapper P/Invoke
  binding (`ResonanceNative`, `DllImport("resonanceaudio")`). The package conveys **no native
  files** (repository package-content policy forbids `.so`/`runtimes` entries in module
  packages); consumers deploy the tracked binary from
  `lib/resonance-audio/2022.09/runtimes/linux-x64/native/libresonanceaudio.so` (sha256
  `99b0834e9e5f89d9b0577e603bcc512189dc63eb83dcbfb3dbcf87679e48937f`, 1,143,512 bytes). Where
  the native is not loadable, `Initialize` catches `DllNotFoundException`, logs, and reports
  not-initialized (never a fake success); all driver surfaces stay safe (guard paths tested).
  Full provenance: [lib/resonance-audio/2022.09/manifest.json](lib/resonance-audio/2022.09/manifest.json)
  and "Runtime tracked native binaries" below; module dossier
  [docs/migration/modules/audio-drivers-resonance-audio-frozen.md](docs/migration/modules/audio-drivers-resonance-audio-frozen.md).
- License: **Apache-2.0** (Resonance Audio, Google — graduated to open source). Upstream
  `resonance-audio/resonance-audio` is archived at `4556a46afd4ffae092aa281bfd072eb0279d3a29`
  (2022-09-08; no tags/releases; GitHub license API: Apache-2.0); the
  `Heretical-Solutions/Fork-resonance-audio` HEAD is that exact commit (no Heretical-specific
  commits — the Heretical delta is build-time only: `third_party/eigen` swapped to upstream
  Eigen 3.4.0 for modern GCC + the thin C wrapper `resonance_c_api.cpp` + static-core link, per
  the source project's spatial-audio PLAN docs and the binary's embedded debug-path strings).
  Exact text: [licenses/ResonanceAudio-2022.09-LICENSE.txt](licenses/ResonanceAudio-2022.09-LICENSE.txt)
  (sha256 `cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30`; the fork's
  LICENSE at the frozen commit — unmodified Apache-2.0 boilerplate). No upstream NOTICE file;
  attribution per the source project's own template: "Copyright (c) 2017-2023 Google,
  https://github.com/resonance-audio/resonance-audio".
- Disclosed limitations (recorded in the manifest): the wrapper source `resonance_c_api.cpp` is
  absent from the fork tree/history/remote, the Unity source repo, and the searched filesystem
  (present at build time, removed since) — the shipped binary cannot be fully rebuilt from
  recorded source (the core portion is rebuildable from fork commit `4556a46` + documented
  configuration); the Eigen 3.4.0 swap is an uncommitted local change; the build logs do not
  record the exact fork commit (HEAD unchanged since the 2022-09-08 archive — SoLoud disclosure
  class); **linux-x64 only** (no Windows/macOS/mobile native exists). The binary is committed as
  a reproducible snapshot with a byte-exact fetch-verify sync command from the pinned source
  revision (MiniAudio/SoLoud precedent).

### MeshGeneration.IO — Silk.NET.Assimp 2.23.0 (+ native assimp 6.0.2)

- `HereticalSolutions.MeshGeneration.IO` (landed 2026-12-16, owner-approved 2026-12-16 batch 6;
  decision ID assigned at integration) introduces the runtime third-party package dependency
  `Silk.NET.Assimp`, exact-pinned (`[2.23.0]`, exact-only) in the root `Directory.Packages.props`
  and declared **only** in `modules/MeshGeneration.IO/src/HereticalSolutions.MeshGeneration.IO`
  — the smallest project that consumes it (the assimp bootstrap/exporter/importer). The 2.23.0
  pin matches the already-landed `Silk.NET.Core`/`Silk.NET.Maths`/`Silk.NET.SDL`/`Silk.NET.OpenAL`
  family consumers; `Silk.NET.Assimp` is the family's first binding-package consumer beyond
  Core/Maths. The source asmdef's legacy `Core` umbrella, `Heretical.Math`, `Silk.NET.Maths`, and
  `Heretical.Logging.Interfaces` references are excluded — a body-level census resolves none of
  them in the landed files (see the module dossier).
- Source: <https://github.com/dotnet/Silk.NET> (nuspec `repository` commit
  `94605142f7b7bd6e69c9201e8e721d245c69eb7e`; NuGet package `Silk.NET.Assimp` 2.23.0, nupkg
  sha256 `3542e71b820dc7f57bf8b19cd240b19cf093e319123da9e8f578d42108b18758`). Dependency form:
  NuGet package reference, runtime (not build-only, not vendored — consumers resolve the package
  from the configured feed).
- License: **MIT** for the managed binding — nuspec `<license type="expression">MIT</license>`;
  the shared Silk.NET MIT text (Ultz Limited + .NET Foundation and Contributors) at
  [licenses/Silk.NET-2.23.0-LICENSE.txt](licenses/Silk.NET-2.23.0-LICENSE.txt) (already evidenced
  for DearImGui/OpenALSoft/SDL2/SilkNETExtensions.Linux; indexed in
  [licenses/README.md](licenses/README.md)).
- Transitive inventory (measured on `net10.0` from the committed lock): `Silk.NET.Core` 2.23.0
  (MIT), `Silk.NET.Maths` 2.23.0 (MIT; resolves with no transitive dependencies on `net10.0`),
  `Ultz.Native.Assimp` 6.0.2 (**BSD-3-Clause** — the assimp 6.0.2 native binaries; the exact
  `assimp/assimp` `v6.0.2` (commit `fb375dd8c0a032106a2122815fb18dffe0283721`) LICENSE captured at
  [licenses/Ultz.Native.Assimp-6.0.2-LICENSE.txt](licenses/Ultz.Native.Assimp-6.0.2-LICENSE.txt),
  "Copyright (c) 2006-2021, assimp team"; the package bundles no license file — its nuspec
  declares the BSD-3-Clause expression), `Microsoft.Extensions.DependencyModel` 9.0.9 (MIT) and
  `Microsoft.DotNet.PlatformAbstractions` 3.1.6 (MIT; each bundles a `LICENSE.TXT`
  content-identical to the already-evidenced
  [licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt)).
  Unlike `Silk.NET.OpenAL` (which declares no native package), `Silk.NET.Assimp` declares
  `Ultz.Native.Assimp` `[6.0.2]` in every dependency group, so the assimp native arrives through
  the declared graph — exactly as `Ultz.Native.SDL` does for DearImGui.
- Native-binary provenance (no hand-copied binaries — AGENTS.md §5/§6.4): the assimp natives
  arrive only as `Ultz.Native.Assimp`'s `runtimes` assets (nupkg sha256
  `b7a8da0d48ea87bc6e362e3c707abe09b143718787676fd6007ebf6fedc1af2a`): linux
  `libassimp.so.6`/`libassimp.so.5` (linux-x64 sha256 `674eae72083f2bd5678e4caad89d3977e2cdf6de56887dc162a7cf86a2b66515`
  / `583be6a57428dd3969de3d096d501bf76292671bd93792fd0460258426395a97`), osx
  `libassimp.6.dylib`/`libassimp.5.dylib`, win `Assimp64.dll`/`Assimp32.dll`; RIDs present:
  linux-arm, linux-arm64, linux-x64, osx-arm64, osx-x64, win-arm64, win-x64, win-x86 (the
  ledger's earlier "No linux-arm64 found" note is superseded — 6.0.2 ships linux-arm64). The
  bundled assimp version is 6.0.2 per the package's release notes ("Updated to Assimp 6.0.2");
  the linux-x64 native's SONAME is `libassimp.so.6`. Native loading and assimp export/import
  round-trips were verified at runtime on the verification host: the module's imported tests
  resolved the linux-x64 native through `Silk.NET.Core`'s `RuntimesFolderResolver` and all 7
  tests executed (0 ignored), including the three assimp round-trip tests.
- Local modifications: none. Distributed files: the `HereticalSolutions.MeshGeneration.IO`
  package conveys only the first-party assembly/XML documentation, the product MIT license, and
  the module README; every third-party package (including the native one) is a declared/resolved
  dependency, not a conveyed payload. No NOTICE file in either package. No corresponding-source
  obligation beyond the published NuGet packages.
- Version resolution record: `Silk.NET.Assimp` 2.23.0 follows the product's exact Silk.NET
  family pin (Core/Maths/SDL/OpenAL already landed at 2.23.0); the native `Ultz.Native.Assimp`
  6.0.2 is the version the binding declares — no separate election. See
  `docs/migration/third-party-ledger.md` and the module dossier.

### Navmesh — DotRecast.Core/.Recast/.Detour 2026.1.3

- `HereticalSolutions.Navmesh` (landed 2026-12-17, owner-approved 2026-12-17 batch 7;
  decision ID assigned at integration) is the engine-independent navmesh + pathfinding core.
  It depends on the already-landed first-party `HereticalSolutions.Navmesh.Interfaces`,
  `HereticalSolutions.Pathfinding.Navmesh.Interfaces`, and `HereticalSolutions.Logging.Interfaces`
  contracts and on exactly three third-party runtime dependencies, declared exact-only as
  `DotRecast.Core`, `DotRecast.Recast`, and `DotRecast.Detour` `[2026.1.3]` in
  `Directory.Packages.props` and in the module project — the only project that consumes them:
  - `DotRecast.Core` 2026.1.3 (**Zlib**; upstream
    [ikpil/DotRecast](https://github.com/ikpil/DotRecast), nuspec records repository commit
    `693b8f8d2e38b9d5ae98bf38510738c9f703c365`; the nuspecs carry no license element and the
    packages bundle no license file, so the license text was captured from the upstream
    repository at that commit:
    [licenses/DotRecast-2026.1.3-LICENSE.txt](licenses/DotRecast-2026.1.3-LICENSE.txt),
    "Copyright (c) 2015 Mikko Mononen memon@inside.org, Piotr Piastucki, choi ikpil
    ikpil@naver.com"). NuGet SHA-256
    `be011f228f633a1efb5fa925c232754a3d629aeb08d3e982ce142abaca473d5f`. The C# port of the
    Recast/Detour core (navigation-mesh voxelization, contours, polygon meshes, and Detour
    pathfinding; pure managed code — no native payloads).
  - `DotRecast.Recast` 2026.1.3 (Zlib; same upstream/commit/license text; depends on
    `DotRecast.Core` 2026.1.3). NuGet SHA-256
    `645dbe60cb235a145829c4472079ef05ba267e24d1e30fc140f0e609d7eb4d68`.
  - `DotRecast.Detour` 2026.1.3 (Zlib; same upstream/commit/license text; depends on
    `DotRecast.Core` 2026.1.3). NuGet SHA-256
    `dd9bb5cb7f276319015f672526ae997e5ab686ff499f8b171ada69edd287fa0e`.
  The `net10.0` transitive closure is exactly the three packages above (`DotRecast.Recast` and
  `DotRecast.Detour` each pull `DotRecast.Core` 2026.1.3, which has no dependencies); all
  three are Zlib. No other third-party runtime package enters this dependency.
- Upstream lineage: DotRecast is a C# port of [recastnavigation](https://github.com/recast/recastnavigation)
  (zlib, "Copyright (c) 2015 Mikko Mononen memon@inside.org" — the upstream copyright carried
  in the DotRecast `LICENSE.txt`); the product distributes only the DotRecast NuGet packages,
  so the DotRecast license text is the operative notice.
- Local modifications: none to the third-party packages. Distributed files: the
  `HereticalSolutions.Navmesh` package conveys only the first-party assembly/XML documentation,
  the product MIT license, and the module README; every DotRecast package is a
  declared/resolved dependency, not a conveyed payload. No NOTICE file in any package. The
  zlib license's source-availability notice applies to source distributions; the product
  redistributes only the published NuGet packages, and the full license text is recorded above
  per repository policy. Version resolution: 2026.1.3 is the version recorded as observed for
  this family in the migration ledger (the latest release at inspection was 2026.3.1, published
  2026-08-02; the pin follows the recorded observation and the source API compiles and tests
  pass against it). See `docs/migration/third-party-ledger.md` and the module dossier.
### Entities.ArchECS / Entities.Events / Entities.Transform.ArchECS — Arch 2.1.0 (+ measured transitive closure)

- `HereticalSolutions.Entities.ArchECS` and `HereticalSolutions.Entities.Events` (landed
  2026-12-17, owner-approved 2026-12-17 batch 7; decision ID assigned at integration)
  introduce the runtime third-party package dependency `Arch` — the maintained upstream Arch
  ECS library — exact-pinned (`[2.1.0]`, exact-only) in the root `Directory.Packages.props`
  and declared **only** in the three consuming source projects:
  `modules/Entities.ArchECS/src/HereticalSolutions.Entities.ArchECS`,
  `modules/Entities.Events/src/HereticalSolutions.Entities.Events`, and
  `modules/Entities.Transform.ArchECS/src/HereticalSolutions.Entities.Transform.ArchECS`
  (the last landed 2026-12-27 with the ECS hierarchy/transform decomposition; it reuses the
  landed pin, electing no new version). The sibling
  `HereticalSolutions.Entities.Systems` carries **no** third-party dependency (FlowPipeline
  only). The Unity source project consumed Arch through NuGetForUnity (its `.gitignore`
  excludes `Assets/Plugins/NuGet/`, so no DLL is tracked at the pin); the migration ledger's
  recorded observation of the resolved pair (Arch 2.1.0 / Arch.LowLevel 1.1.5) and the
  source's own "Arch 2.1" inline notes are the version evidence; newer upstream releases
  (2.2.0, 3.x) exist but were not elected — the pin is the source-consumed version.
- Source: <https://github.com/genaray/Arch> (nuspec `repository` commit
  `04d52e7268eb6f376ca4841a0c204334120c5e9d`; NuGet package `Arch` 2.1.0, nupkg sha256
  `f29c58ec7a884df0411fb1a54e154a2c1597a9b7f8815a8c29ad0cb0e33a7505`). Dependency form:
  NuGet package reference, runtime (not build-only, not vendored — consumers resolve the
  package from the configured feed).
- License: **Apache-2.0** for the managed library — nuspec `<license
  type="expression">Apache-2.0</license>`; the text was captured from the upstream
  repository `LICENSE.MD` at the pinned commit (Copyright 2022 Lars Matthäus/genaray) and
  is recorded at [licenses/Arch-2.1.0-LICENSE.txt](licenses/Arch-2.1.0-LICENSE.txt)
  (indexed in [licenses/README.md](licenses/README.md)).
- Transitive inventory (measured on `net10.0` from the committed locks):
  `Arch.LowLevel` 1.1.5 (**Apache-2.0** —
  <https://github.com/genaray/Arch.Extended>, nuspec commit
  `bf59a7af98f43cc6f14506721d71ee4ea803383c`, nupkg sha256
  `c2924619629ddb25162447a3e3761d8a19f5317c0027018e14588040befe43e6`; upstream `LICENSE.MD`
  recorded at
  [licenses/Arch.LowLevel-1.1.5-LICENSE.txt](licenses/Arch.LowLevel-1.1.5-LICENSE.txt)),
  `Collections.Pooled` 2.0.0-preview.27 (**MIT** — Copyright (c) Joel Mueller, based on code
  from the .NET Foundation; captured from the package's bundled `LICENSE.txt` at
  [licenses/Collections.Pooled-2.0.0-preview.27-LICENSE.txt](licenses/Collections.Pooled-2.0.0-preview.27-LICENSE.txt);
  nupkg sha256
  `67ce8b0a296f3f58a566e7a07b2ff4be52b992680ba8ecf1212b06f27e0aadf0`),
  `CommunityToolkit.HighPerformance` 8.2.2 (**MIT** — .NET Foundation and Contributors;
  captured from the package's bundled `License.md` at
  [licenses/CommunityToolkit.HighPerformance-8.2.2-LICENSE.txt](licenses/CommunityToolkit.HighPerformance-8.2.2-LICENSE.txt);
  nupkg sha256
  `b10fe9f2ddaf4f56afff60b18c8dbbb4d215a66b54c211112d746b22e80c9f4f`; the package also
  bundles a `ThirdPartyNotices.txt`),
  `Microsoft.Extensions.ObjectPool` 7.0.0 (**MIT** — nuspec SPDX expression; the package's
  bundled `THIRD-PARTY-NOTICES.TXT` contains the .NET Foundation MIT text identical to the
  already-evidenced
  [licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt);
  nupkg sha256
  `2719713e78e659b12160b3569529fe90dc547f0be5c602a22858e42726069f96`), and
  `ZeroAllocJobScheduler` 1.1.2 (**Apache-2.0** —
  <https://github.com/genaray/ZeroAllocJobScheduler>, nuspec commit
  `84e28b9116651e37ab26d72041b8f35765c21a8e`, nupkg sha256
  `2fb6d18ca3e0e485f8ba29bfb1f4ae646b71d161c14f392f7dfc46375d88849a`; upstream `LICENSE.MD`
  recorded at
  [licenses/ZeroAllocJobScheduler-1.1.2-LICENSE.txt](licenses/ZeroAllocJobScheduler-1.1.2-LICENSE.txt)).
  `System.Runtime.CompilerServices.Unsafe` 6.0.0, declared by `Arch`/`Arch.LowLevel`, is
  inbox on `net10.0` and filtered from the restore graph (contributes no assets — the same
  pattern as `Silk.NET.OpenAL`'s `System.Buffers` edge); its bundled `LICENSE.TXT` is
  content-identical to the already-evidenced Microsoft .NET Libraries text regardless.
- Local modifications: none. Distributed files: the three packages convey only
  first-party assemblies/XML documentation, the product MIT license, and the module README;
  every Arch-family package is a declared/resolved dependency, not a conveyed payload. No
  NOTICE file in any package. No corresponding-source obligation beyond the published NuGet
  packages. No native binaries (all-managed closure).
- Version resolution record: `Arch` 2.1.0 is the version the Unity source project resolved
  (ledger observation; the source's inline notes reference "Arch 2.1"); the exact pin
  replaces the source's untracked NuGetForUnity copy. See
### Entities.Transform.ArchECS — Arch 2.1.0 (third consumer; no new dependency)

- Third-wave consumer (2026-12-27) —
  `modules/Entities.Transform.ArchECS/src/HereticalSolutions.Entities.Transform.ArchECS`:
  the Arch-backed local-transform provider (`ArchLocalTransformProvider`) moved out of the
  backend-agnostic hierarchy module into a backend-named module per the repository convention
  that `Entities.*` modules are backend-agnostic unless the backend is named at the end. It
  declares the already-landed `Arch` pin (`[2.1.0]`, exact-only) — no new version elected. The
  measured `net10.0` transitive closure from the committed lock is the identical six-package
  Arch closure measured above (`Arch` 2.1.0, `Arch.LowLevel` 1.1.5, `Collections.Pooled`
  2.0.0-preview.27, `CommunityToolkit.HighPerformance` 8.2.2,
  `Microsoft.Extensions.ObjectPool` 7.0.0, `ZeroAllocJobScheduler` 1.1.2); no new third-party
  node.
- The four sibling modules of the decomposition (`HereticalSolutions.Entities.Hierarchy`,
  `HereticalSolutions.Entities.Hierarchy.Interfaces`, `HereticalSolutions.Entities.Transform`,
  `HereticalSolutions.Entities.Transform.Interfaces`) carry **no** third-party dependency —
  the pure-hierarchy domain and the backend-agnostic transform domain are engine-backend
  agnostic.
- Local modifications: none. Distributed files: the package conveys only its first-party
  assembly/XML documentation, the product MIT license, and the module README; every Arch-family
  package is a declared/resolved dependency, not a conveyed payload. No NOTICE file. No
  corresponding-source obligation beyond the published NuGet packages. No native binaries
  (all-managed closure).
### AssetPipeline.Archives — K4os.Compression.LZ4 1.3.8 (optional LZ4_SUPPORT-gated codec)

- `HereticalSolutions.AssetPipeline.Archives` (landed 2026-12-17, owner-approved batch 7 re-run;
  decision ID assigned at integration) introduces K4os.Compression.LZ4 as an **optional** runtime
  third-party package dependency: exact-pinned `[1.3.8]` (exact-only) in the root
  `Directory.Packages.props` and declared **only** in
  `modules/AssetPipeline.Archives/src/HereticalSolutions.AssetPipeline.Archives` — the package that
  consumes it. The codec is confined to `Lz4Codec.cs` behind the whole-file `#if LZ4_SUPPORT` gate;
  the default build does not define `LZ4_SUPPORT` and uses the zero-dependency `NoneCodec`, so the
  K4os package is a declared dependency that the default compilation does not exercise. Whether the
  gate is stripped or the codec stays an isolated optional define is a pending owner decision
  (recorded in the module dossier); LZ4 support is not dropped.
- Source: <https://github.com/MiloszKrajewski/K4os.Compression.LZ4> (nuspec `projectUrl`/
  `repository`; NuGet package `K4os.Compression.LZ4` 1.3.8). Dependency form: NuGet package
  reference, runtime (not build-only, not vendored — consumers resolve the package from the
  configured feed).
- License: **MIT**, copyright "Copyright (c) 2017 Milosz Krajewski" (upstream `LICENSE`); the exact
  upstream `LICENSE` text at the package's repository tag `1.3.8` (commit
  `f5a25b7d72e2e41550fe20662597169ff11c3b60`) is captured at
  [licenses/K4os.Compression.LZ4-1.3.8-LICENSE.txt](licenses/K4os.Compression.LZ4-1.3.8-LICENSE.txt)
  (indexed in [licenses/README.md](licenses/README.md)). The nuspec carries only a `licenseUrl` (no
  `<license>` element and no bundled license file), so the text was captured from the upstream
  repository at the matching tag.
- Transitive inventory: **none** — the 1.3.8 nuspec `net6.0` dependency group (the group `net10.0`
  resolves) is empty, and the committed `packages.lock.json` records `K4os.Compression.LZ4 1.3.8`
  with no transitive dependencies for `net10.0`.
- Local modifications: none. Distributed files: the `HereticalSolutions.AssetPipeline.Archives`
  package conveys only first-party assemblies/XML documentation, the product MIT license, and the
  module README; the K4os.Compression.LZ4 package itself is a declared dependency, not a conveyed
  payload. No corresponding-source obligation beyond the published NuGet package; no NOTICE file in
  the package.
- Version resolution record: the source folder resolved no K4os version at the migration pin (no
  `packages.config`/`csproj`/`deps.json` at `Assets/Scripts/Framework/AssetPipelineV3.Archives`);
  the ledger had earlier recorded **1.3.8** from package metadata as the candidate. The product pins
  the ledger's recorded version **1.3.8** (the block-level `LZ4Codec.Encode`/`Decode` +
  `LZ4Level.L00_FAST` API the source uses is present and identical in 1.3.8, verified against the
  distributed package); upstream later stable releases 1.3.9/1.3.10 exist and were not elected (no
  source-resolved anchor; the ledger row stands). nupkg sha256
  `3a64f72703b8aa99190cbed7aa216a642cb1c928fae2cf6dfa65dc3754fe2320`. See
  `docs/migration/third-party-ledger.md` and the module dossier.
### Networking.LiteNetLib — LiteNetLib 2.1.5

- `HereticalSolutions.Networking.LiteNetLib` (landed 2026-12-17, owner-approved batch 7
  re-run; decision ID assigned at integration) is the engine-independent LiteNetLib
  reliable-UDP transport adapter over the landed `HereticalSolutions.Networking.Interfaces`
  contracts. It depends on the already-landed first-party
  `HereticalSolutions.Networking.Interfaces` and `HereticalSolutions.Logging.Interfaces`
  contracts and on exactly one third-party runtime dependency, declared exact-only as
  `LiteNetLib` `[2.1.5]` in `Directory.Packages.props` and in the module project:
  - `LiteNetLib` 2.1.5 (MIT; upstream
    [RevenantX/LiteNetLib](https://github.com/RevenantX/LiteNetLib), nuspec records repository
    commit `aa6d03e548b8d23308905431be6f2273a5c0f363`; the nuspec carries only the SPDX `MIT`
    expression and no license file, so the MIT text was captured from the upstream repository
    `LICENSE.txt` at that commit:
    [licenses/LiteNetLib-2.1.5-LICENSE.txt](licenses/LiteNetLib-2.1.5-LICENSE.txt),
    "Copyright (c) 2025 Ruslan Pyrch"; the repository copy is stored LF-normalized per
    `text=auto`). Lite reliable-UDP library for .NET/Mono. NuGet SHA-256
    `889ec9ee4ce65319cf65996b5215b32632283d1eefa3d675fd37a524fc2ff97c`.
- The `net10.0` transitive closure is exactly `LiteNetLib` 2.1.5 (MIT) — both nuspec dependency
  groups (`net8.0`, `.NETStandard2.1`) are empty; the package ships `lib/net8.0/LiteNetLib.dll`
  (+ XML) and `lib/netstandard2.1/LiteNetLib.dll` (+ XML), no `runtimes/` assets, no native
  payload, no license file. No other third-party runtime package enters this dependency.
- API-compatibility verification (metadata-level, before landing): every LiteNetLib symbol the
  six source files use was confirmed present and accessible in `lib/net8.0/LiteNetLib.dll` —
  the `NetManager(INetEventListener, PacketLayerBase = null)` constructor, the public
  `NetManager` configuration fields (`UnconnectedMessagesEnabled`, `PingInterval`,
  `DisconnectTimeout`, `ReconnectDelay`, `MaxConnectAttempts`) and `ChannelsCount` property,
  `Start`/`Stop`/`PollEvents`/`Connect`, `NetPeer.Address`/`Ping`/`Send(byte[], DeliveryMethod)`
  (via the `LiteNetPeer` base), `NetPacketReader.AvailableBytes`/`GetBytes(byte[], int, int)`
  (via the `NetDataReader` base), `DisconnectInfo.Reason`, `ConnectionRequest.AcceptIfKey`,
  the seven abstract `INetEventListener` members the source implements, and the three
  default-interface-implementation members (`OnMessageDelivered`, `OnNtpResponse`,
  `OnPeerAddressChanged`) the source need not implement; the `DeliveryMethod` and
  `DisconnectReason` enum members used all exist. The locked-mode restore and the 0-warning
  Release build are the authoritative confirmation.
- Local modifications: none to the third-party package. Distributed files: the
  `HereticalSolutions.Networking.LiteNetLib` package conveys only the first-party assembly
  and XML documentation, the product MIT license, and the module README; `LiteNetLib` is a
  declared/resolved dependency, not a conveyed payload. No NOTICE file in the package. No
  corresponding-source obligation beyond the published NuGet packages.
- Version resolution record: `2.1.5` is the nuget.org latest stable at landing (2026-12-17),
  consistent with the landed YamlDotNet/CsvHelper/JoltPhysicsSharp "exact-pin the reviewed
  version" precedent; the earlier source working-tree audit observed `2.1.4` (recorded in
  `docs/migration/third-party-ledger.md` section B; no `packages.config`, plugin folder, or
  nuspec exists at the source pin itself). The source-used API surface is present in 2.1.5
  (verified above); 2.1.4 remains on the feed should a future consumer need the observed
  version. See `docs/migration/third-party-ledger.md` and the module dossier.
### Physics.Bepu — BepuPhysics/BepuUtilities 2.5.0-beta.33

- `HereticalSolutions.Physics.Bepu` (landed 2026-12-17, owner-approved
  alpha-family replacement batch; decision ID assigned at integration) is the
  engine-independent Bepu physics simulation surface: the per-collidable
  contact material model, the narrow-phase pair-response callbacks, and the
  gravity/damping pose-integrator callbacks extracted (adapted) from the
  Unity-first alpha wrapper. It depends on exactly two third-party runtime
  packages, declared exact-only as `BepuPhysics` `[2.5.0-beta.33]` and
  `BepuUtilities` `[2.5.0-beta.33]` in `Directory.Packages.props` and in the
  module project:
  - `BepuPhysics` 2.5.0-beta.33 (Apache-2.0; upstream
    [bepu/bepuphysics2](https://github.com/bepu/bepuphysics2), nuspec records
    repository commit `29ed466870534c413aba9eeccd813cf15d135d0b`; published
    2026-10-11 and listed; the nuspec carries only the SPDX `Apache-2.0`
    expression and the package bundles no license file). Speedy real-time
    rigid-body physics simulation library. NuGet SHA-256
    `9c1db047cd7b3597cd808d7b94a1ef6626e0041e305bb3d8fe41aa658c3f1d03`.
  - `BepuUtilities` 2.5.0-beta.33 (Apache-2.0; same upstream repository and
    nuspec commit; empty dependency group). Supporting utilities library for
    BEPUphysics v2. NuGet SHA-256
    `d1cf1bb261720fef05d197b4de9f17e06bac6d2a6c7574a6de88bc21122c26ea`.
- **Beta-pin owner approval:** the 2026-12-17 alpha-family audit
  (`docs/migration/audit-2026-12-17-alpha-family-replacement.md`) flagged that
  no product precedent exists for a beta pin; the owner approved the beta pin
  on 2026-12-17 (binding owner gate) because the audit verified the maintained
  upstream NuGet distribution exists (author bepuentertainment, `net8.0`, pure
  managed, published 2026-10-11) while the last stable release `2.4.0` dates
  to 2022-02-18. The alpha project's vendored 288-file BepuPhysics source tree
  is not imported; the maintained NuGet route is used instead (binding owner
  gate 2).
- License text: the full Apache-2.0 text is reused from
  [licenses/BepuPhysics2-LICENSE.txt](licenses/BepuPhysics2-LICENSE.txt)
  (sha256 `4cd13f7a31e98f51c4fb960a115e9a9ab9c42284ca5d5c9b5ccbcf322de45bfd`)
  per the audit — verified byte-identical to both the alpha project's vendored
  `Assets/ThirdParty/bepuphysics2/LICENSE.md` and the upstream `LICENSE.md`
  fetched at the nuspec-recorded commit `29ed466870534c413aba9eeccd813cf15d135d0b`.
  The upstream repository has no `NOTICE` file at that commit (404 plus root
  listing), so there are no NOTICE obligations. Apache-2.0 attribution is
  satisfied by the retained license text and the unmodified-package record
  above; the third-party libraries are consumed unmodified as published
  packages (no local modifications).
- The `net10.0` transitive closure is exactly `BepuPhysics` 2.5.0-beta.33 +
  `BepuUtilities` 2.5.0-beta.33 (Apache-2.0): `BepuPhysics` depends on
  `BepuUtilities` `[2.5.0-beta.33]` exactly (already a direct dependency),
  whose `net8.0` dependency group is empty; both packages ship only
  `lib/net8.0` managed assemblies (+ XML), consumable from `net10.0`, with no
  `runtimes/` assets, no native payload, and no license file. No other
  third-party runtime package enters this dependency.
- API-compatibility verification (at landing): the three extracted types were
  compiled against `lib/net8.0/BepuPhysics.dll` + `BepuUtilities.dll` in a
  0-warning Release build under `TreatWarningsAsErrors`, and the authored
  33-test suite exercises the real engine end-to-end (simulation creation,
  body/static addition, narrow-phase and pose-integrator callbacks through
  `Simulation.Create` and single-threaded `Timestep`); the locked-mode restore
  and the passing suite are the authoritative confirmation.
- Local modifications: none to the third-party packages. Distributed files:
  the `HereticalSolutions.Physics.Bepu` package conveys only the first-party
  assembly and XML documentation, the product MIT license, and the module
  README; `BepuPhysics`/`BepuUtilities` are declared/resolved dependencies,
  not conveyed payloads. No NOTICE file in either package. No
  corresponding-source obligation beyond the published NuGet packages.
- See `docs/migration/third-party-ledger.md` and the module dossier.

### Codegen — Microsoft.CodeAnalysis.CSharp 5.3.0 + Scriban 7.2.4 (+ Newtonsoft.Json consumer)

- `HereticalSolutions.Codegen` (landed 2026-12-17, owner-approved batch 8; decision ID
  assigned at integration) is the engine-independent Scriban-templated code-generation
  toolkit: `ScribanCodeGenerator` template rendering with attribute-driven generation and
  optional `dotnet format` lint integration, `.gmeta` incremental-generation metadata, and
  `TemplateBasedSourceGenerator`, a Roslyn incremental source generator. It declares two
  new third-party runtime dependencies, exact-only in `Directory.Packages.props` and
  declared only in the implementation project, plus the already-pinned Newtonsoft.Json
  consumer recorded above:
  - `Microsoft.CodeAnalysis.CSharp` 5.3.0 (**MIT**; upstream
    [dotnet/roslyn](https://github.com/dotnet/roslyn), nuspec records repository commit
    `16f9bd284cd49604ac82998bfe778a8eb16d4347`). The nuspec carries only the SPDX `MIT`
    expression and the Roslyn packages bundle no license file —
    `Microsoft.CodeAnalysis.CSharp`/`Microsoft.CodeAnalysis.Common` bundle a
    `ThirdPartyNotices.rtf` carrying the .NET Compiler Platform MIT notice (the same .NET
    Foundation MIT text as the captured license), and `Microsoft.CodeAnalysis.Analyzers`
    bundles a `ThirdPartyNotices.txt` third-party source compliance notice (Microsoft's
    source-availability offer) — so the MIT text was captured from the upstream repository
    `License.txt` at that commit:
    [licenses/Microsoft.CodeAnalysis.CSharp-5.3.0-LICENSE.txt](licenses/Microsoft.CodeAnalysis.CSharp-5.3.0-LICENSE.txt),
    "Copyright (c) .NET Foundation and Contributors"; the repository copy is stored
    LF-normalized per `text=auto`. NuGet SHA-256
    `0378f19591327e0127f6e9e1a10a9b3ac034c1dfe603c69a93a75196ee661c85`.
  - `Scriban` 7.2.4 (**BSD-2-Clause**; upstream
    [scriban/scriban](https://github.com/scriban/scriban), nuspec records repository commit
    `4ca0455a39d7bcafccb545420028ae014b1cc2aa`). The nuspec carries the SPDX `BSD-2-Clause`
    expression and the package bundles no license file, so the text was captured from the
    upstream repository `license.txt` at that commit:
    [licenses/Scriban-7.2.4-LICENSE.txt](licenses/Scriban-7.2.4-LICENSE.txt),
    "Copyright (c) 2016-2026, Alexandre Mutel". NuGet SHA-256
    `a1a9c768f4acdebdd25c07b3ddf0466071607bf644860ac45bf44716f5cde7b8`.
- The measured `net10.0` transitive closure (committed `packages.lock.json`) is exactly:
  `Microsoft.CodeAnalysis.CSharp` 5.3.0 → `Microsoft.CodeAnalysis.Common` 5.3.0 (NuGet
  SHA-256 `3b94556ea0165cbd8570236d9fe74f01527fe5a89ac5cf27416a23252b31eb5c`) +
  `Microsoft.CodeAnalysis.Analyzers` 5.3.0-2.25625.1 (NuGet SHA-256
  `5b609a2def9fa670f6ff654bea33d6fc2b75eea3ade2519928ad97f0753b30b2`), `Scriban` 7.2.4
  (both nuspec dependency groups declare no `net8.0`/`net10.0` dependencies — zero
  transitives; the `net8.0` asset group is consumable from `net10.0`), and
  `Newtonsoft.Json` 13.0.3 (empty dependency map). No `System.*` package resolves on
  `net10.0` — the Roslyn `.NETStandard2.0`-group `System.*` edges are inbox-filtered.
  Both Roslyn packages ship `lib/net10.0` + `lib/netstandard2.0` managed assemblies
  (+ XML documentation), no `runtimes/` assets, no native payload, no license file.
- Version resolution record: `Microsoft.CodeAnalysis.CSharp` **5.3.0** is the
  pin-anchored version — the source project's `Packages/` folder at the pin carries
  `Microsoft.CodeAnalysis.Analyzers` `5.3.0-2.25625.1`, exactly the analyzer version the
  Roslyn 5.3.0 `net10.0` dependency group declares (third-party-ledger section A row);
  upstream later stables (5.6.0/5.9.0/5.12.0/5.13.0) exist and were reviewed but not
  elected, keeping the recorded anchor. `Scriban` **7.2.4** is the version this ledger
  recorded as observed for the Codegen family (third-party-ledger section A row; no
  package-resolution artifact exists at the source pin itself); upstream later stables
  through 7.6.1 exist and were reviewed but not elected, keeping the recorded observation.
  The source-used API surface was verified to compile against both elected versions
  (0-warning Release build under `TreatWarningsAsErrors`, locked-mode restore, and the
  module test suite are the authoritative confirmation).
- Build-time note: `Microsoft.CodeAnalysis.Analyzers` contributes Roslyn
  analyzer-authoring rules (RS1041/RS1036) to the module build; both are suppressed via
  `NoWarn` with documented justification — the `[Generator]`-attributed
  `TemplateBasedSourceGenerator` lives in a `net10.0` assembly (the `net10.0`-only
  policy, D-103) and the generator performs file I/O by design (`.g.cs`/`.gmeta` written
  beside the source), so the rules cannot be satisfied without an out-of-scope
  architecture change. See the module dossier.
- API-compatibility verification (metadata-level, before landing): every Roslyn symbol
  the source files use was confirmed present and accessible in `lib/net10.0` —
  `IIncrementalGenerator`, `[Generator]`/`GeneratorAttribute`,
  `IncrementalGeneratorInitializationContext`/`SyntaxProvider.CreateSyntaxProvider`,
  `RegisterSourceOutput`, `SourceProductionContext.AddSource`/`ReportDiagnostic`,
  `Diagnostic.Create`/`DiagnosticDescriptor`/`DiagnosticSeverity`,
  `TypedConstantKind.Array`, `AttributeData.NamedArguments`,
  `INamedTypeSymbol.GetAttributes()`/`ContainingNamespace.ToDisplayString()`,
  `ClassDeclarationSyntax`/`ModifierList`/`SyntaxNode`, `SourceText.From`, and
  `GeneratorSyntaxContext`; every Scriban symbol was confirmed present and accessible in
  `lib/net8.0` — `Template.Parse`/`Render`/`HasErrors`/`Messages`, `TemplateContext`/
  `PushGlobal`/`TemplateLoader`, `ScriptObject.Import`, `ITemplateLoader`
  (`GetPath`/`Load`/`LoadAsync`), and `SourceSpan`.
- Local modifications: none to the third-party packages. Distributed files: the
  `HereticalSolutions.Codegen` package conveys only the first-party assembly and XML
  documentation, the product MIT license, and the module README; every Roslyn/Scriban/
  Newtonsoft package is a declared/resolved dependency, not a conveyed payload. No NOTICE
  file in any package. No corresponding-source obligation beyond the published NuGet
  packages.
- First-party edges: `HereticalSolutions.Linter` and
  `HereticalSolutions.Logging.Interfaces` at `0.1.0-alpha.1` (project references). Zero
  `UnityEngine` coupling. The module `Templates/BaseHelpers.Helper.scriban` helper asset
  is a module source asset linked into the test output and is NOT packed. See
  `docs/migration/third-party-ledger.md` ("Accepted Codegen dependency inventory") and
  the module dossier.
- Additional consumer (build-only, no new pin): `HereticalSolutions.Profiling.DeepProfiling.Generator`
  (landed 2026-12-19, DeepProfiling sequence PR-B; decision IDs assigned at integration) declares the
  same exact pin `[5.3.0]` in
  `modules/Profiling.DeepProfiling.Generator/src/HereticalSolutions.Profiling.DeepProfiling.Generator`
  as a `PrivateAssets="all"` compile-time reference — the package is an analyzer-only NuGet package
  (`analyzers/dotnet/cs/`), the Roslyn edge is build-only (empty nuspec dependency group; the compiler
  host supplies Roslyn at consume time), and the pin, license text, transitive inventory, and notices
  are unchanged. The legacy `ISourceGenerator` surface additionally triggers RS1042/RS2008 under the
  Roslyn 5.3.0 analyzer set (suppressed with documented justification — see the module dossier and
  `migration.json`). See `docs/migration/modules/profiling-deepprofiling-generator.md`.
### MSDF.Baking.MsdfSharp — MSDF-Sharp.Core 1.0.2, FreeTypeSharp 3.0.1 (+ vendored MsdfAtlasGen/FontLoader source, FreeType 2.13.2 native via package runtimes)

- `HereticalSolutions.MSDF.Baking.MsdfSharp` (landed 2026-12-17, owner-approved alpha-family
  replacement batch; decision ID assigned at integration) is the engine-independent MSDF atlas
  baking backend implementing the landed `HereticalSolutions.MSDF.Interfaces` baking contracts.
  It depends on the already-landed first-party `HereticalSolutions.MSDF.Interfaces` and
  `HereticalSolutions.MSDF` packages and on two third-party runtime dependencies, declared
  exact-only in `Directory.Packages.props` and in the module project:
  - `MSDF-Sharp.Core` 1.0.2 (MIT; upstream
    [ExtraBinoss/MSDFGen-Sharp](https://github.com/ExtraBinoss/MSDFGen-Sharp), nuspec records
    repository commit `1a3ab3d446436f113c52ed04fcaa90591920ced5`; the nuspec carries only the
    SPDX `MIT` expression and no license file, and the upstream repository ships no `LICENSE`
    file, so the canonical MIT text declared at the nuspec `licenseUrl`
    <https://licenses.nuget.org/MIT> is recorded with its provenance header in
    [licenses/MSDF-Sharp-1.0.2-LICENSE.txt](licenses/MSDF-Sharp-1.0.2-LICENSE.txt)). The
    msdfgen core geometry/generation library (`Msdfgen.Core.dll`, `lib/net9.0`), zero
    dependencies. NuGet SHA-256
    `a1bf88c7ccaa4179172646f1a110a6f75ab2040493f8a973380a9f7aad947699`.
  - `FreeTypeSharp` 3.0.1 (MIT binding; upstream
    [ryancheung/FreeTypeSharp](https://github.com/ryancheung/FreeTypeSharp), nuspec records
    repository commit `c40f515aee55c0c467f08de23fdd0472e5570654` and copyright "Copyright 2024
    ryancheung"; the binding license text is the upstream repository `LICENSE.txt` at that
    commit: [licenses/FreeTypeSharp-3.0.1-LICENSE.txt](licenses/FreeTypeSharp-3.0.1-LICENSE.txt),
    "Copyright (c) 2022 ryancheung"). The FreeType binding plus per-RID native libraries
    (`runtimes/` assets: linux-x64/arm64, osx-x64/arm64, win-x64/x86/arm64 —
    `libfreetype.so`/`.dylib`/`.dll`, FreeType 2.13.2). Zero dependencies. NuGet SHA-256
    `364ef094782f9668fcad8487275b492abd117a1cea1e0b767fbec746afbc820f` (re-downloaded and
    re-verified byte-identical to the copy the 2026-12-17 audit verified against the alpha
    project's natives).
- **FreeType License election (owner-approved 2026-12-17, binding):** the bundled FreeType
  native is dual-licensed FTL-OR-GPL; the product complies under the **FreeType License (FTL)**,
  the permissive option — exact text (2006-Jan-27 revision, from the freetype project at the
  `VER-2-13-2` tag) in [licenses/libfreetype-2.13.2-FTL.txt](licenses/libfreetype-2.13.2-FTL.txt).
  The native statically bundles zlib 1.2.13 (version string re-verified inside the linux-x64
  `libfreetype.so` at landing); the zlib license notice is recorded in
  [licenses/zlib-1.2.13-LICENSE.txt](licenses/zlib-1.2.13-LICENSE.txt) (text from `zlib.h`
  v1.2.13). Native provenance: the FreeTypeSharp `freetype` submodule (ryancheung/freetype
  fork) at commit `c685f68d0afbc5d7a3ad289a8923c5bb08d3f7b4`. No native is vendored or tracked
  in the product: natives arrive only as the `FreeTypeSharp` package's `runtimes` assets
  resolved by consumers (no `lib/` manifest needed — JoltPhysics.Native precedent).
- The `net10.0` transitive closure is exactly `MSDF-Sharp.Core` 1.0.2 + `FreeTypeSharp` 3.0.1 —
  both nuspec dependency groups for the consumable TFMs are empty; `MSDF-Sharp.Core` ships
  `lib/net9.0/Msdfgen.Core.dll` (+ XML), `FreeTypeSharp` ships `lib/net8.0/FreeTypeSharp.dll`
  (+ XML) and the `runtimes/` natives above, no license files in either package.
- **Vendored library source (no NuGet route without the forbidden Extensions closure):** the
  `MsdfAtlasGen` (17 files) and `Msdfgen.Extensions/FontLoader.cs` sources from the same
  upstream commit `1a3ab3d446436f113c52ed04fcaa90591920ced5` are vendored as adapted C# 9
  source (16 byte-identical; `FontLoader.cs` and `Types.cs` carry documented C# 9/language
  adaptations). Their only NuGet distribution — the `MSDF-Sharp` meta package 1.0.2 containing
  `MsdfAtlasGen.dll` — requires `MSDF-Sharp.Extensions` 1.0.2, which drags
  `SixLabors.ImageSharp` 3.1.12 (four open advisories), forbidden by the owner gate; the alpha
  project vendored around the same exclusion. Attribution and per-file provenance: "Runtime
  adapted-source attribution" below; the exact 18-file allowlist with source/target SHA-256 is
  in `modules/MSDF.Baking.MsdfSharp/migration.json`. `Msdfgen.Core` is NOT vendored (consumed
  as the NuGet package above); `CsvExporter.cs`/`FntExporter.cs` are excluded (unused metadata
  exporters).
- API-compatibility verification: the vendored `MsdfAtlasGen` source compiles against the NuGet
  `Msdfgen.Core.dll` from the identical upstream commit; the 0-warning Release build under
  `TreatWarningsAsErrors` and the 28-test passing suite (including end-to-end bakes through
  FreeType native loading, packing, edge coloring, and MSDF generation) are the authoritative
  confirmation.
- Local modifications: none to the third-party packages. Distributed files: the
  `HereticalSolutions.MSDF.Baking.MsdfSharp` package conveys the first-party assembly and XML
  documentation, the product MIT license, the module README, this notice file, and the four
  license texts above (vendored-source attribution travels with the package — SpacePartitioning
  precedent); `MSDF-Sharp.Core` and `FreeTypeSharp` are declared/resolved dependencies, not
  conveyed payloads. No NOTICE file in the upstream packages; the alpha project's
  `Assets/ThirdParty/MsdfGenSharp/NOTICE.md` is superseded by these records. No
  corresponding-source obligation beyond the published NuGet packages and the upstream
  repositories above.
- Version resolution record: `MSDF-Sharp.Core` 1.0.2 is the nuget.org latest stable at landing
  (2026-12-17; versions 1.0.0/1.0.1/1.0.2 exist) and the version the owner gate pins.
  `FreeTypeSharp` 3.0.1 is pinned by the owner gate because the alpha's FreeTypeSharp.dll and
  all three platform natives were verified byte-identical to the official 3.0.1 package; the
  newer 3.1.0 (nuget.org latest) was reviewed but not elected — its natives were not verified
  identical to the alpha's. `MSDF-Sharp.Extensions` 1.0.2 and the `MSDF-Sharp` meta package
   1.0.2 exist but are not used (forbidden Extensions/ImageSharp closure). See
   `docs/migration/third-party-ledger.md` and the module dossier.
### VideoPlayer — LibVLCSharp 3.9.7.1 (LGPL-2.1-or-later)

- `HereticalSolutions.VideoPlayer` (landed 2026-12-17, owner-approved batch 9; decision ID
  assigned at integration) is the engine-independent video player core over the landed
  `HereticalSolutions.VideoPlayer.Interfaces` contracts. It depends on the already-landed
  first-party `HereticalSolutions.VideoPlayer.Interfaces` contracts and on exactly one
  third-party runtime dependency, declared exact-only as `LibVLCSharp` `[3.9.7.1]` in
  `Directory.Packages.props` and in the module project:
  - `LibVLCSharp` 3.9.7.1 (**LGPL-2.1-or-later**; the official VideoLAN C# binding for the
    libVLC multimedia library, author VideoLAN, upstream
    [videolan/LibVLCSharp](https://code.videolan.org/videolan/LibVLCSharp), nuspec records
    repository commit `1f84e0679cd48b73c3a3f6176c45a3c554398b6a`; the nuspec carries only the
    SPDX `LGPL-2.1-or-later` expression and the package bundles no license file, so the text
    was captured from the upstream repository `LICENSE` at that commit — the standard GNU
    Lesser General Public License v2.1:
    [licenses/LibVLCSharp-3.9.7.1-LICENSE.txt](licenses/LibVLCSharp-3.9.7.1-LICENSE.txt)).
    NuGet SHA-256
    `9e7b378962cbedb6ab1b58357222170ff3c51467ddaafe8d1eee06e09d525b45`. Version election:
    3.9.7.1 is the pin-anchored version — the source's own recorded dependency manifest
    (`Assets/Scripts/Framework/Video player/module.dependencies.json`, "reflects the
    CURRENTLY INSTALLED packages") and the source `INSTALLATION.md` managed-package table
    both record exactly 3.9.7.1; the nuget.org latest stable at landing (3.10.2) was reviewed
    and not elected (the Navmesh/Codegen pin-anchored precedent).
- The `net10.0` transitive closure is exactly `LibVLCSharp` 3.9.7.1 — its `net10.0` nuspec
  dependency group is empty (zero transitives); the package ships `lib/net10.0/LibVLCSharp.dll`
  (+ XML) among its per-TFM managed assemblies, **no `runtimes/` assets, no native payload**
  (its nuspec states "LibVLC needs to be installed separately, see VideoLAN.LibVLC.*
  packages"). `LibVLCSharp.VideoClipboard` is not needed (the source uses no VideoClipboard
  API) and is not declared.
- Native libVLC resolution (host-provided; the product conveys and tracks no libVLC native):
  the backend's `LibVLCSharpBridge` resolves natives from caller-supplied candidate
  directories, conventional bundle locations, and system paths. Linux: system libVLC
  (`libvlc.so.5`/`libvlccore.so.9` on the loader path) or a manual bundle — there is no
  official Linux VideoLAN NuGet (verified empirically: this host's system VLC 3.0.20 loaded
  and the module's capability-gated smoke suite decoded real frames end-to-end).
  Windows/macOS: the official `VideoLAN.LibVLC.Windows` 3.0.23.1 / `VideoLAN.LibVLC.Mac`
  3.1.3.1 NuGet native trees (the versions the source `libvlc-manifest.json` records); a
  host passes the extracted directory through `candidateLibraryDirs`.
- **LGPL distribution implications (flagged):** both the binding and the native libVLC library
  are LGPL-2.1-or-later. The product package conveys only the first-party assembly and XML
  documentation, the product MIT license, and the module README; `LibVLCSharp` is a
  declared/resolved dependency, not a conveyed payload, and no libVLC native is conveyed or
  tracked — so the LGPL obligations attach to consumers who deploy the binding and natives:
  they must preserve the right to modify and replace the libraries (P/Invoke dynamic linking
  satisfies the relinking requirement), ship the LGPL text, and — per the source's own note —
  strip GPL encoder plugins (x264/x265) from any redistributed libvlc `plugins/` tree. The
  product itself redistributes no libVLC native and no LibVLCSharp payload.
- Local modifications: none to the third-party package. No NOTICE file in the package. No
  corresponding-source obligation beyond the published NuGet packages and the upstream
  repositories above.
- API-compatibility verification: the module's four LibVLC-facing source files compile and run
  against `lib/net10.0/LibVLCSharp.dll` 3.9.7.1 (0-warning Release build under
  `TreatWarningsAsErrors`, locked-mode restore, and the 67-test suite — including the 7 native
  smoke tests against the host's system libVLC — are the authoritative confirmation).
- See `docs/migration/third-party-ledger.md` and the module dossier.
  1.0.2 exist but are not used (forbidden Extensions/ImageSharp closure). See
  `docs/migration/third-party-ledger.md` and the module dossier.

### DiligentScript.Lang — Antlr4.Runtime.Standard 4.13.1

- `HereticalSolutions.DiligentScript.Lang` (landed 2026-12-17, owner-approved batch 9
  re-run; ANTLR4 third-party owner-approved 2026-12-17; decision ID assigned at
  integration) is the engine-independent DiligentLang front-end: the ANTLR4-generated
  lexer/parser for the DiligentLang grammar plus the hand-written scope analyzer,
  emitter, and compiler that lower DiligentLang source to bytecode programs. It declares
  one new third-party runtime dependency, exact-only in `Directory.Packages.props` and
  declared only in the implementation project:
  - `Antlr4.Runtime.Standard` 4.13.1 (**BSD-3-Clause**; upstream
    [antlr/antlr4](https://github.com/antlr/antlr4), tag `4.13.1`). The ANTLR
    Organization's official .NET runtime ("The .NET Core C# ANTLR 4 runtime from the
    ANTLR Organization"; authors Eric Vergnaud, Terence Parr, Sam Harwell). The nuspec
    carries the SPDX `BSD-3-Clause` expression
    (licenseUrl <https://licenses.nuget.org/BSD-3-Clause>) and the package bundles no
    license file, so the text was captured from the upstream repository `LICENSE.txt` at
    tag `4.13.1` (blob `5d276941558adc380d467a0a34ae92bbeb6e4fec`, 1480 bytes):
    [licenses/Antlr4.Runtime.Standard-4.13.1-LICENSE.txt](licenses/Antlr4.Runtime.Standard-4.13.1-LICENSE.txt),
    "Copyright (c) 2012-2022 The ANTLR Project. All rights reserved." NuGet SHA-256
    `96fa9174e4d8e094668e12b4b4c2ad238cdb0200dbc9e0401f14f0a730c4c991` (published
    2023-09-11; `lib/net45` + `lib/netstandard2.0` managed assemblies with XML
    documentation; no `runtimes/` assets, no native payload, no NOTICE file).
- Package election record: the legacy `Antlr4.Runtime` NuGet (owner Sam Harwell,
  projectUrl `github.com/tunnelvisionlabs/antlr4cs`) is a different, older lineage whose
  versions stop at 4.6.6 and which does **not** depend on `Antlr4.Runtime.Standard`; it
  cannot pair with ANTLR 4.13.1-generated code. `Antlr4.Runtime.Standard` **4.13.1** is
  the latest published version of the official package and exactly the generator version
  recorded in the headers of the module's four generated parser files ("Generated from
  DiligentLang{Lexer,Parser}.g4 by ANTLR 4.13.1") — generator/runtime version parity. The
  first-party `.g4` grammar files land with the module as the grammar source of record
  (not compiled, not packed), satisfying the ledger's generated-parser provenance
  requirement.
- Measured `net10.0` transitive closure (committed `packages.lock.json`): **none** — both
  nuspec dependency groups (`.NETFramework4.5`, `.NETStandard2.0`) declare no
  dependencies; the `netstandard2.0` asset group is consumable from `net10.0`. No
  `System.*` package resolves.
- Generated-code build note: the ANTLR 4.13.1 C# target emits
  `[System.CLSCompliant(false)]` on each generated type; Roslyn reports CS3021 on a
  type-level CLSCompliant attribute when the assembly carries none, which
  `TreatWarningsAsErrors` promotes. The generated files stay byte-identical (provenance)
  and the project suppresses `3021` (plus `CS1591` for the hand-written files'
  undocumented public members, the VM/Codegen precedent) with documented justification.
  Verified empirically: the four generated files build 0-warning/0-error on `net10.0`,
  `LangVersion` 9.0 with the suppression, and fail with 4× CS3021 without it. See the
  module dossier.
- API-compatibility verification (before landing): the four generated parser files were
  compile-proved against `Antlr4.Runtime.Standard` `[4.13.1]` on `net10.0`/C# 9.0 under
  `TreatWarningsAsErrors` (the only third-party surface they use: `Antlr4.Runtime`,
  `.Atn`, `.Misc`, `.Tree`, `Dfa.DFA`); the hand-written compiler files consume the same
  surface (`AntlrInputStream`, `CommonTokenStream`, `IRecognizer`, `IToken`,
  `IAntlrErrorListener<T>`, `RecognitionException`, visitor contexts) and are verified by
  the module build and the 29-test re-hosted suite (compile-and-run through the real VM).
- Local modifications: none to the third-party package. Distributed files: the
  `HereticalSolutions.DiligentScript.Lang` package conveys only the first-party assembly
  and XML documentation, the product MIT license, and the module README; the ANTLR
  runtime is a declared/resolved dependency, not a conveyed payload. No NOTICE file in
  the package. No corresponding-source obligation beyond the published NuGet package and
  the upstream repository/tag above.
- First-party edges: `HereticalSolutions.DiligentScript.Bytecode` and
  `HereticalSolutions.DiligentScript.VM` at `0.1.0-alpha.1` (project references; the
  VM module of the same batch-9 wave, which transitively brings
  `HereticalSolutions.Logging.Interfaces` and `HereticalSolutions.Asynchronous`). Zero
  `UnityEngine` coupling. See `docs/migration/third-party-ledger.md` and the module
  dossier.

### Profiling.DeepProfiling.Weaving — Mono.Cecil 0.11.4

- `HereticalSolutions.Profiling.DeepProfiling.Weaving` (PR-A of the DeepProfiling
  sequence, owner-approved 2026-12-19; decision ID assigned at integration) introduces
  Mono.Cecil as a runtime dependency of the engine-independent IL-weaving engine, exact-pinned
  `[0.11.4]` in the root `Directory.Packages.props` and declared only in
  `modules/Profiling.DeepProfiling.Weaving/src/HereticalSolutions.Profiling.DeepProfiling.Weaving`.
  0.11.4 is the source's Unity-repackaged version; it restores from nuget.org and the committed
  `packages.lock.json` locks resolved 0.11.4 (contentHash
  `IC1h5g0NeJGHIUgzM1P82ld57knhP0IcQfrYITDPXlNpMYGUrsG5TxuaWTjaeqDNQMBDNZkB8L0rBnwsY6JHuQ==`).
  Reviewed-not-elected: 0.11.5 (local cache, same MIT) and 0.11.6 (latest on the feed).
- Source: <https://github.com/jbevain/cecil> (NuGet package `Mono.Cecil` 0.11.4; upstream
  release commit `04b44978799b4c5268955de2219cda45904aa397`, tag `0.11.4`). Dependency form:
  NuGet package reference, runtime (not build-only, not vendored — consumers resolve the
  package from the configured feed).
- One NuGet package bundles the three assemblies the source asmdef consumed:
  `lib/netstandard2.0/Mono.Cecil.dll`, `Mono.Cecil.Rocks.dll` (used by `MethodWeaver` for
  `SimplifyMacros`/`OptimizeMacros`), and `Mono.Cecil.Pdb.dll` (portable symbol reader/writer).
  There are no separate `Mono.Cecil.Rocks` / `Mono.Cecil.Pdb` NuGet packages on the feed (404).
  `net10.0` resolves the `netstandard2.0` assets; verified by locked restore and the Release build.
- License: MIT (SPDX `MIT`), nuspec `<license type="expression">MIT</license>`; copyright
  "Copyright (c) 2008 - 2015 Jb Evain" / "Copyright (c) 2008 - 2011 Novell, Inc.". Exact
  upstream `LICENSE.txt` at the release commit captured in
  [licenses/Mono.Cecil-0.11.4-LICENSE.txt](licenses/Mono.Cecil-0.11.4-LICENSE.txt). No NOTICE
  file in the package.
- Transitive closure on `net10.0`: none (both nuspec dependency groups are empty; confirmed by
  the committed lock).
- Conveyed form: the `HereticalSolutions.Profiling.DeepProfiling.Weaving` package conveys only
  the first-party assembly and XML documentation, the product MIT license, and the module
  README; the Mono.Cecil package itself is a declared/resolved dependency, not a conveyed
  payload. nupkg SHA-256 `1eb9d1805b0ecdfa805b0d1f5318bfbe4cd977c74c9f9cee79478b41603daafb`;
  bundled assembly SHA-256s `Mono.Cecil.dll` `769a59793d4b8885bbbfbc5aee8f57a0d4e34d275c56c60c03994309b87f67e9`,
  `Mono.Cecil.Rocks.dll` `273292babd45f9f34de5054bd9cdfe1d859a7dbf6f4ad5974fe4ead70698ed5b`,
  `Mono.Cecil.Pdb.dll` `a5249a04ad8fd7dfd47e4d0a620aed0f7eb6051e1ddec102c541ca3e12f6e2a8`.
  See `docs/migration/third-party-ledger.md` and the module dossier.

### Profiling.DeepProfiling.Weaver.MSBuild — Microsoft.Build.Framework/.Utilities.Core 18.6.3 (build-only) + Mono.Cecil bundled closure

- `HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild` (D-5 of the DeepProfiling
  sequence, owner-approved 2026-12-20; owner decisions D-A/D-B/D-C 2026-12-20) is the
  engine-independent MSBuild host task that weaves the DeepProfiling engine's ranges into
  an already compiled `net10.0` assembly in place. It introduces two third-party
  **build-only** dependencies, exact-pinned `[18.6.3]` in the root `Directory.Packages.props`
  and declared only in
  `modules/Profiling.DeepProfiling.Weaver.MSBuild/src/HereticalSolutions.Profiling.DeepProfiling.Weaver.MSBuild`
  with `PrivateAssets="all"`: `Microsoft.Build.Framework` and `Microsoft.Build.Utilities.Core`.
- Dependency form: NuGet package reference, **build-only (not conveyed, not vendored)** —
  `PrivateAssets="all"` keeps both out of the nuspec dependency group (the package conveys
  only the first-party engine dependency); the task's host — the .NET 10 SDK's MSBuild 18.6
  under `dotnet build` and Unity 7's .NET 10 Core MSBuild — supplies both assemblies at
  task-execution time. This is the same build-only shape as the Profiling.DeepProfiling.Generator
  module's Roslyn reference (owner decision D-C, 2026-12-20).
- Version election: **18.6.3** is the 18.6 line of the .NET 10 SDK 10.0.301's bundled MSBuild
  18.6.4 (the `global.json`-pinned SDK; `dotnet msbuild -version`); 18.6.4 is not published as
  a standalone package. The local NuGet cache held only 17.x, but 18.6.3 restores from nuget.org
  and matches the host MSBuild line, so no 17.x fallback was elected.
- Source: <https://github.com/dotnet/msbuild> (nuspec-recorded repository commit
  `84d3e95b46e9154d9504eba69a5fbc6993ff543d`).
- License: MIT (nuspec `<license type="expression">MIT</license>`); copyright
  "Copyright (c) .NET Foundation and contributors". The packages bundle no license file (only
  `notices/THIRDPARTYNOTICES.txt`), so the exact upstream `LICENSE` was captured at the
  nuspec-recorded commit in
  [licenses/Microsoft.Build-18.6.3-LICENSE.txt](licenses/Microsoft.Build-18.6.3-LICENSE.txt)
  (sha256 `9aebac42398b50e652a84a7b92d70e85cd1a9c8746558a743dc6cec11b8d7d3e`).
- Measured `net10.0` build-only transitives (not conveyed): `Microsoft.NET.StringTools` 18.6.3
  (`Microsoft.Build.Framework`), and `System.Configuration.ConfigurationManager` 10.0.3,
  `System.Diagnostics.EventLog` 10.0.3, `System.Security.Cryptography.ProtectedData` 10.0.3
  (`Microsoft.Build.Utilities.Core`).
- NuGet SHA-256: `microsoft.build.framework.18.6.3.nupkg`
  `71517fdfda7bfd2cfd07c52489019c40701999a1fbb584ab43c007731b59d66e`,
  `microsoft.build.utilities.core.18.6.3.nupkg`
  `b501c9322640a6f7d931c8b0d2ad8488ff4018bdc7d77ecdb8d7d2e38c8a38bf`.
- Bundled closure (distinct from the build-only pins): because MSBuild loads the task via
  `UsingTask AssemblyFile` and .NET resolves a task's dependencies from the task assembly's own
  directory (verified against MSBuild 18.6 — a task assembly in `lib/` with the engine in a
  separate package folder fails to load), the package ships the task assembly plus the
  `HereticalSolutions.Profiling.DeepProfiling.Weaving` engine DLL and the three Mono.Cecil
  assemblies the engine uses (`Mono.Cecil.dll`, `Mono.Cecil.Pdb.dll`, `Mono.Cecil.Rocks.dll`;
  `Mono.Cecil.Mdb.dll` is unused and not bundled) beside the `.targets` under
  `buildTransitive/`. The Mono.Cecil binaries are the MIT-licensed 0.11.4 assemblies already
  evidenced in the Weaving section above; their upstream license text rides with them in the
  package at `licenses/Mono.Cecil-0.11.4-LICENSE.txt` (the MSDF.Baking.MsdfSharp bundled-notice
  precedent). The engine DLL is first-party and covered by the product MIT license.
- Conveyed form: the task package conveys its build-time payload (task assembly, engine +
  Mono.Cecil closure, `.targets`), the bundled Mono.Cecil license text, the product MIT license,
  and the module README; neither Microsoft.Build package is a conveyed payload or a declared
  dependency. See `docs/migration/third-party-ledger.md` and the module dossier.
### Networking.LiteEntitySystem — LiteEntitySystem 1.3.0 (+ LiteNetLib 2.1.5 and K4os.Compression.LZ4 1.3.8 transitives)

- `HereticalSolutions.Networking.LiteEntitySystem` (NET-02 proof-of-integration,
  owner-approved dependency election 2026-12-20; decision ID assigned at integration) is the
  engine-independent LiteEntitySystem replication adapter over the EntityUniverse. It depends
  on the landed first-party `HereticalSolutions.Entities.Interfaces`,
  `HereticalSolutions.Entities.Universe.Interfaces`, and `HereticalSolutions.Entities.Multiworld`
  projects (the distributed package stays engine-backend-agnostic — no Arch edge; the module's
  test project references `HereticalSolutions.Entities.ArchECS` and `HereticalSolutions.Entities`
  as the proof's domain backends) and on two third-party runtime dependencies declared in
  `Directory.Packages.props` and in the module project — one new, one existing:
  - `LiteEntitySystem` 1.3.0 (Apache-2.0; upstream
    [grolschoff/LiteEntitySystem](https://github.com/grolschoff/LiteEntitySystem), tag `1.3.0`
    at commit `60001563f15c955d493959552b7b2d9b083dac4f` verified against the tag-pinned
    source; the nuspec carries the SPDX `Apache-2.0` expression and no license file, so the
    Apache-2.0 text was captured from the upstream `LICENSE` at that commit:
    [licenses/LiteEntitySystem-1.3.0-LICENSE.txt](licenses/LiteEntitySystem-1.3.0-LICENSE.txt),
    and the upstream `NOTICE` ("LiteEntitySystem / Copyright 2023 Ruslan Pyrch") at the same
    commit: [licenses/LiteEntitySystem-1.3.0-NOTICE.txt](licenses/LiteEntitySystem-1.3.0-NOTICE.txt);
    repository copies are stored LF-normalized per `text=auto`). High-level, engine-independent
    server/client entity replication library. NuGet SHA-256
    `d488857961ca3395a752456591483a2ae0015951fa98158cbb74a769bc442f43` (verified against the
    live feed re-download at election time, matching the NET-01 provenance audit).
  - `LiteNetLib` `[2.1.5]` (MIT — the landed floor; NOT a new election) declared directly by the
    module project: the session composition binds the LiteNetLib API directly, and central
    package management does not floor transitives — a transitive-only consumer of LiteEntitySystem
    resolves LES's declared `2.0.1` (measured). See the OPEN-NET-01 proof below.
- The `net10.0` transitive closure adds exactly `LiteEntitySystem` 1.3.0 plus two already-landed
  packages with no version movement: `K4os.Compression.LZ4` 1.3.8 (Apache-2.0/MIT; the
  already-landed exact `[1.3.8]` pin matches LES's declared `1.3.8` exactly —
  no resolution movement; see the AssetPipeline.Archives section) and `LiteNetLib` (LES
  declares `2.0.1`; the module's DIRECT `[2.1.5]` declaration wins — CPM does not floor
  transitives, so the direct declaration is required; the OPEN-NET-01 binary-compatibility
  proof is recorded in `docs/migration/third-party-ledger.md` and the decisions document).
  The package ships `lib/netstandard2.1/LiteEntitySystem.dll` (+ XML) and
  `lib/net8.0/LiteEntitySystem.dll` (+ XML), no `runtimes/` assets, no native payload, no
  license file, and two packaged first-party LES components conveyed inside the nupkg:
  `RefMagic.dll` (serialization codegen runtime) and `analyzers/dotnet/cs/LiteEntitySystemAnalyzer.dll`
  (the LES0001 Error-diagnostic source analyzer, auto-referenced by the package's
  `analyzers/dotnet/` folder) — both first-party LES components under the same Apache-2.0
  license, with no separate license text.
- API-compatibility verification (metadata-level, at election time): every LiteNetLib symbol
  the LES 1.3.0 assemblies bind was confirmed present and signature-identical in the landed
  `LiteNetLib` 2.1.5 — `LiteNetPeer.Tag`/`.NetManager` fields, `LiteNetPeer.Send(ReadOnlySpan<byte>,
  DeliveryMethod)`, `LiteNetPeer.GetMaxSinglePacketSize(DeliveryMethod)`,
  `LiteNetManager.TriggerUpdate()`, `NetPacketProcessor` (ctor/`Write`/`WriteNetSerializable`/
  `ReadPacket`/`SubscribeReusable`/`SubscribeNetSerializable`/`RegisterNestedType`),
  `NetDataWriter`/`NetDataReader` members, and the `DeliveryMethod` enum members. One breaking
  interface change was found between 2.0.1 and 2.1.5 and does not affect LES:
  `ILiteNetEventListener.OnConnectionRequest` takes `ConnectionRequest` in 2.0.1 but
  `LiteConnectionRequest` in 2.1.5 (2.1.5 is the transitional release carrying both the 2.0.x
  `Lite*` family LES binds and the new 2.1.x `Net*` family the product's own transport module
  uses); LES never binds the listener (host-side only), so its binary compatibility holds —
  listener implementors (the adapter sessions) compile against the elected floor. The runtime
  proof is the module's integration test suite, which exercises the real LiteNetLib transport
  (including the reflective class-request path) against the 2.1.5 assemblies on `net10.0`.
  See `docs/migration/third-party-ledger.md` and the decisions document for the full record.
- Local modifications: none to the third-party package. Distributed files: the
  `HereticalSolutions.Networking.LiteEntitySystem` package conveys only the first-party
  assembly and XML documentation, the product MIT license, and the module README;
  `LiteEntitySystem`, `LiteNetLib`, and `K4os.Compression.LZ4` are declared/resolved
  dependencies, not conveyed payloads. The Apache-2.0 attribution and the upstream NOTICE
  ride with the captured license texts above; no corresponding-source obligation beyond the
  published NuGet package and the upstream repository at the pinned commit.
- Version election record: `1.3.0` is the version named by the NET-01 provenance audit and the
  owner-approved 2026-12-20 election ("LiteEntitySystem may be added as a pinned NuGet
  dependency"); the exact pin follows the repo's exact-pin convention (brackets = exact). The
  LiteNetLib declaration stays at the landed `[2.1.5]` floor — no new LiteNetLib version is
  introduced; the module declares it directly (the session composition binds the LiteNetLib API,
  and CPM does not floor transitives). See `docs/migration/third-party-ledger.md` and the module
  README.

### DI.Microsoft — Microsoft.Extensions.DependencyInjection 10.0.16

- `HereticalSolutions.DI.Microsoft` (an **authored** module — the Framework's first concrete DI
  container backend over the landed `HereticalSolutions.DI.Interfaces` contracts) introduces
  Microsoft.Extensions.DependencyInjection, exact-pinned `[10.0.16]` (exact-only) in the root
  `Directory.Packages.props`; within the module it is declared **only** in
  `modules/DI.Microsoft/src/HereticalSolutions.DI.Microsoft` — the smallest project that
  consumes it. Neither `HereticalSolutions.DI.Interfaces` nor `HereticalSolutions.DI` carries it.
- MIT (nuspec `<license type="expression">MIT</license>`; the package bundles no license file);
  the exact upstream text was captured from the `dotnet/dotnet` repository `LICENSE.TXT` at the
  nuspec-recorded commit `70751fcf866e05a69b085a8d9e233b5da81aef80` ("Copyright (c) .NET
  Foundation and Contributors"; repository copy LF-normalized per `text=auto`) at
  `licenses/Microsoft.Extensions.DependencyInjection-10.0.16-LICENSE.txt`.
- Measured `net10.0` transitive closure from the committed lock:
  `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.16 — the same MIT expression and
  the same .NET Foundation text, covered by the captured license; no other transitive package
  resolves on `net10.0`.
- NuGet SHA-256: `microsoft.extensions.dependencyinjection.10.0.16.nupkg`
  `68bb743999b51a8133e3471ddd26b6f362147b07f523114a37eff5e7b34898f7`;
  `microsoft.extensions.dependencyinjection.abstractions.10.0.16.nupkg`
  `21dad509c3aadc685fbc2582c0025cd47b8e8aac3e22298c427b6a88e8713b9a`.
- Version election: 10.0.16 is the latest stable 10.0.x on nuget.org at landing; the excluded
  Unity source shadow project `DIV2.MicrosoftDI` was observed at 10.0.3 (same 10.0 line) —
  reviewed and not elected (this module is authored, not imported).
- The package conveys only first-party assemblies/XML documentation, the product MIT license,
  and the module README; the Microsoft.Extensions.DependencyInjection package itself remains a
  declared dependency, not a conveyed payload.

### DI.Autofac — Autofac 7.1.0

- `HereticalSolutions.DI.Autofac` (an **authored** module — the Framework's Autofac DI
  container backend over the landed `HereticalSolutions.DI.Interfaces` contracts, promoted
  from the Engine repository's engine-local Autofac backend) introduces Autofac,
  exact-pinned `[7.1.0]` (exact-only) in the root `Directory.Packages.props`; within the
  module it is declared **only** in `modules/DI.Autofac/src/HereticalSolutions.DI.Autofac` —
  the smallest project that consumes it. Neither `HereticalSolutions.DI.Interfaces` nor
  `HereticalSolutions.DI` carries it.
- MIT (nuspec `<license type="expression">MIT</license>`; the package bundles no license
  file); the exact upstream text was captured from the `autofac/Autofac` repository `LICENSE`
  at the nuspec-recorded tag `v7.1.0` / commit
  `331a693bfe6f4b344dca81890634f0a6945d6ba7` ("Copyright © 2014 Autofac Project"; repository
  copy LF-normalized per `text=auto`) at
  `licenses/Autofac-7.1.0-LICENSE.txt`.
- Measured `net10.0` transitive closure from the committed lock: **empty** — Autofac 7.1.0
  declares `System.Diagnostics.DiagnosticSource` 4.7.1 for its `net6.0`/`net7.0`/
  `netstandard2.1` asset groups, but that package is in-box on `net10.0` and is filtered out
  of the restore graph (the same in-box-filtering precedent as NVorbis); no other transitive
  package resolves on `net10.0`.
- NuGet SHA-256: `autofac.7.1.0.nupkg`
  `f54268360ffa015d08db189e31ebf29707cfbbc034a9ca4858f259160cd3eb00`.
- Version election: 7.1.0 is the version the Engine currently pins and locks, so integrating
  this module keeps the Engine's resolved Autofac version unchanged; the excluded Unity source
  shadow project `DIV2.Autofac` was observed at 9.1.0 via NuGetForUnity, and 9.1.0 is
  published on nuget.org — bumping this module to 9.1.0 is a follow-up election (it would
  move the Engine to a new Autofac major version at integration), reviewed and not taken here
  (this module is authored, not imported).
- The package conveys only first-party assemblies/XML documentation, the product MIT license,
  and the module README; the Autofac package itself remains a declared dependency, not a
  conveyed payload.

## Runtime tracked native binaries

### Audio.Drivers.MiniAudio — miniaudio 0.11.25 (tracked `libminiaudio.so`, linux-x64)

- `HereticalSolutions.Audio.Drivers.MiniAudio` (landed 2026-12-14, owner-approved batch 5;
  decision ID assigned at integration) introduces the product's first **tracked native
  binary** dependency: miniaudio 0.11.25, consumed through the driver's from-scratch P/Invoke
  binding (`MiniAudioNative`, `DllImport("miniaudio")`). The package declares only
  first-party dependencies (`HereticalSolutions.Audio.Core`,
  `HereticalSolutions.Audio.Interfaces`, `HereticalSolutions.Logging.Interfaces`) and
  carries **no native files** — the repository package-content policy forbids
  `.so`/`runtimes` entries in package payloads — so consumers deploy the
  platform-appropriate native where the host loads it; the driver probe-fails cleanly at
  `Initialize` (reports not-initialized, never a fake success, and logs a warning) when the
  native library is not loadable.
- Tracked binary: `lib/miniaudio/0.11.25/runtimes/linux-x64/native/libminiaudio.so` —
  sha256 `13f5f082bd3e327aa1de09bba98cd1dad6ead4955b82d71c89bd246ba30610d2`, 811032 bytes.
  Provenance manifest: `lib/miniaudio/0.11.25/manifest.json` (dependency name/version,
  source repositories and exact commits, build command and toolchain, RID, file hashes,
  license references, and the sync command).
- Source: upstream `mackron/miniaudio` commit
  `9634bedb5b5a2ca38c1ee7108a9358a4e233f14d` ("Version 0.11.25", David Reid);
  `Heretical-Solutions/Fork-miniaudio`'s HEAD is that exact upstream commit (clean pure
  mirror — GitHub reports the identical SHA, author, message, and tree). Source inputs:
  `miniaudio.c` sha256
  `ab1984bb9804ffd7b0303813595d0b345a8a86c34da1daffc353a14b34102a65`, `miniaudio.h` sha256
  `ac7af4de748b7e26b777f37e01cee313a308a7296a3eb080e2906b320cc55c89`. Tracked-blob origin:
  the Unity source project (`Heretical-Solutions/Heretical-Unity-Projects` at
  `e095e8099479b0028f83e968934f43380af4cd0d`, path
  `Assets/Plugins/Native/miniaudio/linux-x64/libminiaudio.so`, git blob
  `a2b991447d5681fbe1609d59c8427171c566d24e`). The binary embeds the miniaudio 0.11.25
  version string and exports the full P/Invoke surface used by the binding (1179 exported
  symbols, verified).
- Build: `gcc -O2 -fPIC -shared miniaudio.c` with GCC 13.3.0
  (Ubuntu 13.3.0-6ubuntu2~24.04.1 — embedded ELF `.comment`), as documented in the source
  project's spatial-audio plan caveats. A same-toolchain rebuild on the verification host
  reproduces the identical exported-symbol set but not a byte-identical file (810968 vs
  811032 bytes); the manifest records the tracked blob as authoritative and the byte-exact
  fetch from the source pin as the primary sync path.
- License: the upstream LICENSE at the pinned commit offers a choice between the
  **Unlicense (public-domain dedication)** and **MIT No Attribution** (SPDX
  `Unlicense OR MIT-0`; copyright David Reid). The product complies under the public-domain
  option; the exact dual text is captured at the commit:
  [licenses/miniaudio-0.11.25-LICENSE.txt](licenses/miniaudio-0.11.25-LICENSE.txt)
  (sha256
  `457f1b500e0adf6bc059edddfa78a2f62012e7c3bb43476c20e0bd23b25ba0eb`). No upstream NOTICE
  file; no corresponding-source obligation beyond the public-domain dedication (the source
  is published upstream regardless).
- Rejected alternative: `MiniaudioSharp` 1.0.2 (present only in the uncommitted Unity NuGet
  working tree; not tracked at the source pin) bundles **win-x64 natives only** — no
  linux-x64 — and the driver does not use its C# layer (source caveats). No MiniaudioSharp
  package dependency is declared anywhere in the product.
- Dependency form: tracked repository binary under the workspace's reproducible
  `lib/<dependency>/<version>/manifest.json` rules; runtime; linux-x64 only for now. Other
  platform natives (win-x64 `miniaudio.dll`, macOS `libminiaudio.dylib`, mobile) are
  follow-up candidates that must satisfy the same manifest rules before distribution.
- Secondary consumer: `HereticalSolutions.SpatialAudio.MiniAudio` (authored 2026-12-28,
  `feat/spatial-audio-backend`) consumes the **same tracked binary and P/Invoke integration
  approach** through its composed base driver plus its own spatial P/Invoke bindings
  (`MiniAudioSpatialNative`: attenuation model, rolloff, min/max distance, direction, cone,
  pan, spatialization enable, doppler factor — all present in the 1179-export surface). It
  introduces **no new native dependency** and carries no native in its package payload; the
  same deploy-not-initialized behavior applies.

### Audio.Drivers.ResonanceAudio.Frozen — Resonance Audio fork build (tracked `libresonanceaudio.so`, linux-x64)

- `HereticalSolutions.Audio.Drivers.ResonanceAudio.Frozen` (landed 2026-12-18, owner-approved
  batch 10; decision ID assigned at integration) tracks the product's third fork-built native
  binary (after SoLoud's `libresoloud_x64.so` and miniaudio's `libminiaudio.so`): the Resonance
  Audio binaural DSP core, consumed through the driver's own P/Invoke binding
  (`ResonanceNative`, `DllImport("resonanceaudio")`) over a thin C wrapper
  (`ResonanceAudio_*` exports) statically linked against the frozen core. The package conveys
  **no native files**; consumers deploy
  `lib/resonance-audio/2022.09/runtimes/linux-x64/native/libresonanceaudio.so` (sha256
  `99b0834e9e5f89d9b0577e603bcc512189dc63eb83dcbfb3dbcf87679e48937f`, 1,143,512 bytes) where
  the host loads it; the driver probe-fails cleanly at `Initialize` (reports not-initialized,
  never a fake success) when it is not loadable.
- Tracked binary origin: the Unity source project
  (`Heretical-Solutions/Heretical-Unity-Projects` at
  `e095e8099479b0028f83e968934f43380af4cd0d`, path
  `Assets/Plugins/Native/resonanceaudio/linux-x64/libresonanceaudio.so`, git blob
  `d55bac19784b90c9a53a090b6bdf38ac3d7e5424`; introduced 2026-08-23 in squashed-history commit
  `54dce89d8`). Byte-identical copy at the pin (no rename — the DllImport name resolves
  `libresonanceaudio.so` on linux-x64).
- Source: upstream `resonance-audio/resonance-audio` (Google's Resonance Audio SDK, archived
  2022-09-08, no tags/releases) at `4556a46afd4ffae092aa281bfd072eb0279d3a29` ("Merge pull
  request #62 from marcmutz/cxx20-fix"); `Heretical-Solutions/Fork-resonance-audio`'s HEAD is
  that exact upstream commit (commit identity verified via the GitHub API; `git ls-remote`
  confirms the fork remote; 63 commits, none Heretical-specific). Heretical delta (build-time
  only, per the source project's `Spatial audio/PLAN/{01_RELEASE_NOTES,11_CAVEATS}.md` and the
  binary's embedded debug-path strings): `third_party/eigen` swapped to upstream Eigen 3.4.0
  (gitignored) for modern GCC + thin C wrapper `resonance_c_api.cpp` + static-core link (the
  fork's `build/` CMakeCache records `BUILD_RESONANCE_AUDIO_API=ON`; core artifacts
  timestamped 2026-08-22 23:59 — the session that introduced the binary).
- Build/toolchain: GCC 13.3.0 (Ubuntu 13.3.0-6ubuntu2~24.04.1 — embedded ELF `.comment`; same
  toolchain as the MiniAudio/SoLoud natives); runtime deps `libstdc++`/`libm`/`libgcc_s`/`libc`
  only. Export verification: all 13 driver-bound exports + 2 unbound exports present (`nm -D`);
  451 of the binary's 465 dynamic text symbols match the fork's `libResonanceAudioStatic.a`
  (core tied to the fork static build); runtime probe (ctypes, 2026-12-18) exercised the full
  driver call path (create/source/head-pose/master-volume/render/destroy) successfully.
- **Disclosed limitations** (full record in the manifest): the wrapper source
  `resonance_c_api.cpp` is absent from the fork tree/history/remote, the Unity source repo, and
  the searched filesystem (present at build time, removed since) — a full source rebuild of the
  shipped binary is not possible (the core portion is rebuildable from fork commit `4556a46` +
  documented configuration; recovery path: reimplement the thin wrapper over the fork's public
  `resonance_audio_api.h`); the Eigen 3.4.0 swap is an uncommitted local change; the build logs
  do not record the exact fork commit (HEAD unchanged since the upstream archive — SoLoud
  disclosure class); **linux-x64 only** (the driver's `Info` still claims Windows+Linux per the
  source declaration — carried observation). The binary is committed as a reproducible snapshot
  with a byte-exact fetch-verify sync command from the pinned source revision (MiniAudio/SoLoud
  precedent).
- License: **Apache-2.0** (SPDX `Apache-2.0`; upstream GitHub license API; no upstream NOTICE
  file). Attribution per the source project's own template: "Copyright (c) 2017-2023 Google,
  https://github.com/resonance-audio/resonance-audio". Exact text captured from the fork's
  LICENSE at the frozen commit:
  [licenses/ResonanceAudio-2022.09-LICENSE.txt](licenses/ResonanceAudio-2022.09-LICENSE.txt)
  (sha256 `cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30`). The static core
  is upstream Resonance Audio only (the fork's SADIE/pffft third_party trees are not part of the
  built API target per the CMake configuration; the Eigen headers are templates compiled into
  the core).
- Dependency form: tracked repository binary under the workspace's reproducible
  `lib/<dependency>/<version>/manifest.json` rules
  ([lib/resonance-audio/2022.09/manifest.json](lib/resonance-audio/2022.09/manifest.json));
  runtime; linux-x64 only. Windows/macOS/mobile natives would be on-demand fork builds (the
  source PLAN docs' intent) and must satisfy the same manifest rules before distribution.
### Ozz — ozz-animation 0.16.0 (tracked `libozz_*_r.so`, linux-x64)

- `HereticalSolutions.Ozz` (landed 2026-12-18, owner-approved batch 10 override of the
  earlier Ozz Hold disposition; decision ID assigned at integration) consumes one
  **tracked native binary set**: the ozz-animation runtime natives plus the first-party
  `ozz_c` C API wrapper (`libozz_base_r.so`, `libozz_animation_r.so`,
  `libozz_geometry_r.so`, `libozz_c_r.so`, linux-x64 SSE2 release builds), consumed
  through the CppSharp-generated `OzzC` P/Invoke bindings (`DllImport("ozz_c_r")`). The
  package declares no NuGet dependencies (BCL only) and carries **no native files** — the
  repository package-content policy forbids `.so`/`runtimes` entries in package payloads —
  so consumers deploy the platform-appropriate native where the host loads it.
- Consumer: `HereticalSolutions.CharacterAnimation` (animation-unified rework, 2026-12-29)
  — its `OzzClipSampler` skeletal leg P/Invokes the same `ozz_c` sampling API
  (`ozzc_sampling_job` / `ozzc_sampling_context_create`) through the `Ozz` module's
  `OzzC` bindings to sample ozz animations into the unified character pipeline. Like
  `Ozz`, the `CharacterAnimation` package declares no native NuGet dependency and carries
  **no native files**; consumers deploy the platform-appropriate ozz native where the host
  loads it. The headless module tests exercise the managed composition without the native.
- Tracked binaries: `lib/ozz/0.16.0/runtimes/linux-x64/native/` — sha256 and sizes
  recorded per file. Provenance manifest: `lib/ozz/0.16.0/manifest.json` (dependency
  name/version, source repositories and exact commits, build command and toolchain, RID,
  file hashes, license references, and the sync command).
- Source: upstream `ozz-animation` (Guillaume Blanc) release 0.16.0; first-party fork
  `Heretical-Solutions/Fork-ozz-animation` at commit
  `d0554538de54e3fc23a837121b74a731f23dfb2e` (branch `master`, 2026-07-02; working tree
  clean at inspection) — the fork merges upstream `release/0.16.0` at `6cbdc790` and adds
  the `ozz_c` C API wrapper + CppSharp bindings + build docs at `86c8c8c5`. The managed
  binding source `csharp_bindings/Generated/OzzC.cs` is imported byte-identical from the
  same commit; the six runtime wrappers come from the Unity source project at
  `e095e8099479b0028f83e968934f43380af4cd0d` (`Assets/Scripts/Framework/Ozz.Unity/Runtime/`).
  Tracked-blob origin: the same Unity pin (`Assets/Plugins/OzzAnimation/`, git blobs
  recorded in the manifest).
- Build: CMake Release / `BUILD_SHARED_LIBS=ON` / `ozz_build_c_wrapper=ON`,
  tools/samples/tests/howtos/fbx/gltf OFF; GNU C++ 13.3.0
  (Ubuntu 13.3.0-6ubuntu2~24.04.1), CMake 3.28.3; SSE2 math. Reproducibility (verified at
  landing): a clean rebuild from the recorded commit reproduces every compiled object
  byte-identically and `libozz_base_r.so` byte-identically; the remaining libraries differ
  from a fresh rebuild only in the embedded build-directory RUNPATH (a machine-local path
  — disclosed limitation).
- License: MIT ("Copyright (c) 2020 Guillaume Blanc"), captured verbatim from the fork's
  `LICENSE.md` at the recorded commit:
  [licenses/Ozz-0.16.0-LICENSE.MIT.txt](licenses/Ozz-0.16.0-LICENSE.MIT.txt) (sha256
  `3ddd93e9888fe70b9d61675ceb1c4278a579dc67171678f015de114efe815852`). The `ozz_c`
  wrapper and bindings are first-party Heretical code; the MIT obligation attaches to the
  upstream C++ source compiled into the natives. The module package conveys no native; no
  upstream NOTICE file exists at the recorded commit.
- Security note: the fork's local clone carries an embedded-credential git remote URL
  (observed at the 2026-12-18 audit); the value is deliberately not recorded in this
  repository. The ledger's open Ozz fork-credential review item covers
  rotation/sanitization.
- Dependency form: tracked repository binary under the workspace's reproducible
  `lib/<dependency>/<version>/manifest.json` rules; runtime; **linux-x64 only** at this
  snapshot (Windows natives do not exist at the source pin — the source tracker records
  the Windows plugin gate as TODO; future platform candidate).
### BlockoutBrush — manifold native 2.5.1 (tracked `libmanifoldc.so`, linux-x64)

- `HereticalSolutions.BlockoutBrush` (batch-10 native resolution, 2026-12-18; owner-approved
  "do it, will fix it once it's migrated") tracks the linux-x64 C-FFI native of the manifold
  mesh-boolean library, consumed through the `ManifoldNET` 1.0.7-alpha binding
  (`DllImport("manifoldc")`) as the opt-in native CSG backend (`ManifoldCsgBackend`). The
  binding package ships win-x64-only natives; this tracked file closes the feed gap (batch-9
  deferred platform fix). The package payload carries no native (package-content policy);
  linux-x64 consumers deploy this file from `lib/` next to the application or on the loader
  search path, and `ManifoldCsgBackend.IsAvailable` reports unavailable (never a fake
  success) where it is not loadable. The module test project copies it next to the test
  assemblies so the 5 native-gated cross-backend tests execute on linux-x64.
- Tracked binary: `lib/manifold/2.5.1/runtimes/linux-x64/native/libmanifoldc.so` —
  sha256 `63052e99cabe24ca7c55dca0ad04b7b1acae7ea4a471031960cb8c0cc9414a4f`, 1,402,128
  bytes. Provenance manifest: `lib/manifold/2.5.1/manifest.json` (dependency name/version,
  source repositories and exact commits, build command and toolchain, RID, file hashes,
  license references, bundled-component survey, and the sync command).
- Source: `elalish/manifold` commit
  `d0fb39e8b6964a7fae9bb76f821c5f76b62b6d8d` ("enable tbb", 2024-08-24) — the direct parent
  of the binding build commit `weianweigan/manifold-csharp@94bd588a03bf6c22c41c2bf2539b1c980e497b6e`
  (GitHub API, 2026-12-18: parent SHA + tree identity except two NuGet packaging files); 48
  commits after the `v2.5.1` tag on the 2.5.x line; recorded as "reports as manifold 2.5.1".
  Tracked-blob origin: the Unity source project
  (`Heretical-Solutions/Heretical-Unity-Projects` at
  `e095e8099479b0028f83e968934f43380af4cd0d`, path
  `Assets/Plugins/BlockoutBrush/manifold/linux-x64/libmanifoldc.so`, git blob
  `fa614cc130ca87ce5a5271ea0f2d76fc90ac4739`, introduced `68616d1d` 2026-09-26).
- Build: `cmake -DCMAKE_BUILD_TYPE=Release -DMANIFOLD_PAR=NONE -DMANIFOLD_TEST=OFF
  -DMANIFOLD_EXPORT=OFF -DMANIFOLD_CBIND=ON -DBUILD_SHARED_LIBS=OFF -DCMAKE_SKIP_RPATH=ON`
  (target `manifoldc`) with GCC 13.3.0 (Ubuntu 13.3.0-6ubuntu2~24.04.1 — embedded ELF
  `.comment`) + cmake 3.28.3; serial, **no TBB** (`MANIFOLD_PAR=NONE`, unlike the win-x64
  package natives); glm 1.0.1 + Clipper2 `ff378668baae3570e9d8070aa9eb339bdd5a6aba`
  statically linked via FetchContent. A rebuild from `d0fb39e` on the verification host was
  verified **byte-identical** to the tracked artifact (2026-12-18); the recorded source-plan
  command omitted `CMAKE_BUILD_TYPE` (Release added — disclosed; the unoptimized rebuild
  differs in size with an identical 576-symbol export set).
- License: **Apache-2.0** — the upstream `LICENSE` at `d0fb39e` is byte-identical to the
  captured binding text
  [licenses/ManifoldNET-1.0.7-alpha-LICENSE.txt](licenses/ManifoldNET-1.0.7-alpha-LICENSE.txt)
  (sha256 `c71d239df91726fc519c6eb72d318ec65820627232b2f796219e87dcf35d0ab4`; verified
  equal on both sides 2026-12-18). Statically linked bundled components: glm 1.0.1 (dual
  "The Happy Bunny License or MIT License" per `copying.txt` at tag 1.0.1) + Clipper2
  (BSL-1.0) — all permissive, no copyleft or binary-form attribution obligation; the .so
  conveys no third-party source. No NOTICE files upstream or in the binding fork.
- Verification: the module's 5 native-gated cross-backend tests run and pass against this
  exact file on linux-x64 (43/43, 0 skipped; 2026-12-18).
- Dependency form: tracked repository binary under the workspace's reproducible
  `lib/<dependency>/<version>/manifest.json` rules; runtime; linux-x64 only for now. win-x64
  arrives via the ManifoldNET package's own `runtimes/` assets (`manifoldc.dll` + `tbb12.dll`);
  macOS and other platform natives are follow-up candidates that must satisfy the same
  manifest rules before distribution.
### Profiling.Backends.Tracy — Tracy 0.11.1 (tracked `TracyClient.so`, linux-x64)

- `HereticalSolutions.Profiling.Backends.Tracy` (landed owner-elected 2026-12-18 batch 10
  option A "Tracy backend - do it"; decision ID assigned at integration) consumes the Tracy
  real-time profiler client native through the module's from-scratch P/Invoke binding
  (`TracyNative`, `DllImport("TracyClient")`, 35 entry points). The package declares only the
  first-party `HereticalSolutions.Profiling.Interfaces` dependency and carries **no native
  files** — the repository package-content policy forbids `.so`/`runtimes` entries in package
  payloads — so consumers deploy the native where the host loads it; the module's authored
  `TracyNativeResolver` probes the application directory and the loader search path, and
  `TracyNative.IsAvailable` degrades every surface to a safe no-op (never a fake success) when
  the native is not loadable.
- Tracked binary: `lib/tracy/0.11.1/runtimes/linux-x64/native/TracyClient.so` —
  sha256 `c043b095da88a2236e4dd1f1244cf93ee50b4ecad28acc7bc53ccb8bd961cfbd`, 477952 bytes.
  Provenance manifest: `lib/tracy/0.11.1/manifest.json` (source repository and exact commit,
  build command and flags, toolchain, RID, file hashes, license references, sync command, and
  the dlopen smoke record).
- **Fresh build, not the source-repo binary:** the Unity source project's committed
  `Assets/Plugins/Tracy/linux-x64/TracyClient.so` (sha256 `d0a662d4…`, 482048 bytes) carries no
  manifest, hash record, or toolchain record and is NOT shipped. The product builds its own
  snapshot from upstream `wolfpld/tracy` tag `v0.11.1`, commit
  `5d542dc09f3d9378d005092a4ad446bd405f819a` ("Release 0.11.1.", 2024-08-22), with the
  documented `build-tracy-client.sh` cmake flags verbatim
  (`-DBUILD_SHARED_LIBS=ON -DTRACY_STATIC=OFF -DTRACY_ENABLE=ON -DTRACY_NO_CRASH_HANDLER=ON`
  with sampling/context-switch/systrace/frame-image/vsync explicitly ON, and
  `-DTRACY_ONLY_LOCALHOST -DTRACY_NO_BROADCAST -DTRACY_NO_INVARIANT_CHECK`), under CMake
  3.28.3 and GCC (Ubuntu 13.3.0-6ubuntu2~24.04.1) 13.3.0 (embedded ELF `.comment`), built
  2026-12-18. The fresh binary exports an identical 66-symbol `___tracy*` surface to the
  shipped binary (verified by `nm` diff) and passes the same dlopen smoke call pattern;
  byte identity is NOT established and not claimed (the shipped toolchain is unrecorded).
  ELF details: shared object, x86-64, not stripped, BuildID sha1
  `e49c173f89a3b252174a0e81d5c1d823bb1b030c`, SONAME `libTracyClient.so.0.11.1`; runtime
  dependencies `libstdc++.so.6`, `libgcc_s.so.1`, `libc.so.6`, `ld-linux-x86-64.so.2` (all
  system).
- License: **BSD-3-Clause** — the upstream LICENSE at the pinned commit is the single 3-clause
  BSD text ("Copyright (c) 2017-2024, Bartosz Taudul <wolf@nereid.pl>"), verified at the
  commit; the product complies under it (no dual-license option exists). Exact text captured:
  [licenses/Tracy-0.11.1-LICENSE.txt](licenses/Tracy-0.11.1-LICENSE.txt)
  (sha256
  `b04d971f616a03d75b51ae90bc1db6a3dd9ae195b68636d481539c008e013594`). Binary redistribution
  reproduces the copyright notice, conditions, and disclaimer via this text and these notices
  (BSD-3-Clause §2); no endorsement use of the names. No copyleft or corresponding-source
  obligation beyond the BSD terms; the full upstream source is published regardless. No upstream
  NOTICE file; the client build links only the system C/C++ runtime (no bundled third-party
  components at this configuration).
- Viewer pairing + known viewer-side defect: the Tracy profiler GUI must be v0.11.1 (the
  version this client is locked to). The 0.11.1 viewer segfaults when GPU context NAMES are
  sent; the C# binding never declares or calls `___tracy_emit_gpu_context_name` (GPU contexts
  use ids only) — a reflection test pins that the entry point is never declared. This is a
  viewer-side defect, not a client defect.
- Dependency form: tracked repository binary under the workspace's reproducible
  `lib/<dependency>/<version>/manifest.json` rules; runtime; linux-x64 only for now. Windows
  (`TracyClient.dll`) and macOS (`libTracyClient.dylib`) natives are follow-up candidates that
  must satisfy the same manifest rules before distribution.

## Attachable third-party native binaries (end-user-attached; not conveyed)

Native dependencies that no package conveys and that are never committed to git: the consuming
project attaches them as plain files, verified against a pinned manifest, and may replace them.
These are distinct from the tracked natives above (committed binaries under `lib/` rules) and
from NuGet package dependencies.

### FFmpeg 8.1.2 LGPL-shared (BtbN autobuild) — `HereticalSolutions.ScreenRecording.Encoder.FFmpeg`

- Consuming module: `modules/ScreenRecording.Encoder.FFmpeg` (landed 2026-12-20; owner decision
  "migrate the V2 FFmpeg encoder + do the election now", superseding the 2026-12-19 path-b
  deferral). The Unity consumers are `modules/ScreenRecording.Unity` (composer wiring) and
  `modules/ScreenRecording.Editor` (bootstrapper menu / plugin importer / inspector).
- Election: FFmpeg **8.1.2**, BtbN `autobuild-2026-09-06-13-06` **lgpl-shared** variant, source
  revision `1a748fe2cd43e3ead22fafb1b5b7d77f153898a8`, per-file SHA-256 pinned in
  `modules/ScreenRecording.Encoder.FFmpeg/content/ffmpeg-manifest.json` (RIDs win-x64,
  linux-x64; osx-arm64/osx-x64 pinned as `pending`). The bundled codec components recorded by
  the source manifest and the BtbN build scripts: libvpx (BSD-3-Clause-style), SVT-AV1 (BSD
  3-Clause Clear; the upstream BSD-2 alternative is also captured), openh264 (BSD 2-clause
  style); GPL x264/x265 are excluded at build level in the BtbN `lgpl*` variants, marked
  `expectAbsent` in the manifest, and enforced absent at runtime by
  `FFmpegEnvironment.Validate()`.
- Distribution form: **attachable** — the bootstrapper downloads the pinned archives, verifies
  archive + per-file SHA-256, and extracts them into a plain folder (`Assets/Plugins/FFmpeg/<rid>/`
  in Unity); end users may replace the files. No NuGet package conveys them; no binaries are
  committed; the first-party `ffmpeg_wrapper` C native (Heretical source, not third-party) is
  built by the consumer and `$ORIGIN`-rpath-links the sibling FFmpeg shared libraries.
- License texts captured at the pinned upstream references:
  `licenses/FFmpeg-8.1.2-LICENSE.LGPLv3.txt`, `licenses/FFmpeg-8.1.2-LICENSE.LGPLv2.1.txt`,
  `licenses/libvpx-LICENSE.txt`, `licenses/SVT-AV1-LICENSE.txt`,
  `licenses/SVT-AV1-LICENSE-BSD2.txt`, `licenses/openh264-LICENSE.txt` — provenance (upstream
  repository, exact revision, SHA-256) in `licenses/README.md` §"Attachable FFmpeg native
  election".
- Dynamic-link posture: the wrapper and the encoder link the FFmpeg **shared** libraries
  (lgpl-shared variant); the attachable model keeps redistribution decisions with the end
  user. **A license-version discrepancy is recorded, not resolved**: the source design docs
  claim LGPL-2.1, but the BtbN lgpl variant configures FFmpeg with `--enable-version3`, which
  FFmpeg's configure maps to "LGPL version 3 or later" (the variant bundles `COPYING.LGPLv3`);
  both texts are captured. Qualified license review is a pending owner action; no generic
  compliance is claimed (AGENTS.md §5: configurable native dependencies require
  configuration-specific review before distribution).
- Availability caveat (verified 2026-12-20): the pinned BtbN release is pruned upstream (the
  repository moved `BtbN/FFmpeg-Builds` → `FFmpeg-Builds/FFmpeg-Builds`; old autobuilds are
  rotated out), so the pinned URLs no longer resolve. The owner must source the bundle from
  internal storage or approve a re-pin to a currently available lgpl-shared autobuild with
  re-pinned hashes before the bootstrapper download/verify smoke test.
- Ledger: `docs/migration/third-party-ledger.md` row "FFmpeg native libraries" (updated to
  LANDED 2026-12-20 with the captured provenance and the pending owner actions). Rows 191/192
  (FFmpeg.AutoGen, FFMpegCore) remain NOT USED — the elected design is the source family's own
  first-party wrapper over the attachable bundle.

## Runtime adapted-source attribution

### SpacePartitioning — BepuPhysics v2

- Repository: <https://github.com/bepu/bepuphysics2>.
- Retrospective reference revision: `c230dd1178d6f481d8b3f03c0f595f8ad910b725` (`2026-09-19T23:33:42Z`).
- Reference basis: latest upstream repository revision before the Unity implementation at `2026-09-27T17:51:12Z`; the original documentation did not retain the exact consulted revision, so this is not recovered byte-for-byte lineage.
- License: Apache License 2.0, exact text in `licenses/BepuPhysics2-LICENSE.txt`, SHA-256 `4cd13f7a31e98f51c4fb960a115e9a9ab9c42284ca5d5c9b5ccbcf322de45bfd`.
- Reviewed files at that revision: `BepuPhysics/Trees/Tree.cs` SHA-256 `b53ebd8fd1c7b21838f67036c91ab8eecb6087ff4f4e43f9865d01494af7fcbc`; `Tree_Add.cs` `e60848f9e91420c99950b76625ff09857e49774235a3a81e52b3a82861d2e1ce`; `Tree_Remove.cs` `b37e6b75f7e80615af67c5fec94b5a986bad5f7170cf08e2c88061a88ec51f90`; `Tree_Refit.cs` `376291ddddbf1df6c3b0c8777da7a1d66591065913c9f5b8315e8149cf434c13`.
- Conveyed form: Heretical Solutions' modified generic managed C# source in `modules/SpacePartitioning/src/HereticalSolutions.SpacePartitioning/BVH/DynamicBVH.cs`, compiled into `HereticalSolutions.SpacePartitioning.dll`. The file carries a prominent modification notice. **No BepuPhysics NuGet package, DLL, native library, or source submodule is distributed.**
- The pinned upstream repository root contains no `NOTICE` or `NOTICE.md`; no additional upstream NOTICE content was found.

### SpacePartitioning — Box2D v3

- Repository: <https://github.com/erincatto/box2d>.
- Retrospective reference revision: `956ce4e1e8acddd05a21102629e268ff9321ec50` (`2026-09-24T18:49:14Z`).
- Reference basis: latest upstream repository revision before the Unity implementation at `2026-09-27T17:51:12Z`; not recovered original byte-for-byte lineage.
- License: MIT, copyright Erin Catto 2022; exact text in `licenses/Box2D-LICENSE.txt`, SHA-256 `68a3e676d7e94093b102d5cba0d4e04af812040d6f230c3db67a6664574e43d2`.
- Reviewed file at that revision: `src/dynamic_tree.c`, SHA-256 `bd1bb58eedadf332965e0c0ed853e76fd678427700ec501f7c40806cfab9d3f8`.
- Conveyed form: Heretical Solutions' modified generic managed C# source in `modules/SpacePartitioning/src/HereticalSolutions.SpacePartitioning/BVH/DynamicBVH.cs`, compiled into `HereticalSolutions.SpacePartitioning.dll`. **No Box2D NuGet package, DLL, native library, or C/C++ source is distributed.**

The implementation package contains this notice and both exact upstream license texts. The interfaces package contains no adapted implementation. Machine-readable upstream reference provenance and normal Unity source hashes are in `modules/SpacePartitioning/migration.json`.

### MSDF.Baking.MsdfSharp — MSDFGen-Sharp (MsdfAtlasGen + FontLoader)

- Repository: <https://github.com/ExtraBinoss/MSDFGen-Sharp>.
- Reference revision: `1a3ab3d446436f113c52ed04fcaa90591920ced5` — the exact commit the MSDF-Sharp 1.0.2 NuGet packages (Core/Extensions/meta) record in their nuspec `repository commit` attribute, and the commit the Unity 7 alpha project vendored its `Assets/ThirdParty/MsdfGenSharp` copy from.
- License: MIT declared by the upstream README ("This project is licensed under the MIT License") and by the nuspecs (`<license type="expression">MIT</license>`, licenseUrl <https://licenses.nuget.org/MIT>); the upstream repository ships **no** `LICENSE` file and the nuspecs carry no copyright element, so the canonical MIT text from the declared licenseUrl is recorded with a provenance header at `licenses/MSDF-Sharp-1.0.2-LICENSE.txt`.
- Vendored files at that revision (18; per-file SHA-256 source and target hashes in `modules/MSDF.Baking.MsdfSharp/migration.json`): `MsdfAtlasGen/` — `Charset.cs`, `FontGeometry.cs`, `GlyphGeometry.cs`, `FontMetrics.cs`, `TightAtlasPacker.cs`, `RectanglePacker.cs`, `RectanglePacking.cs`, `SizeSelectors.cs`, `GlyphBox.cs`, `Padding.cs`, `Rectangle.cs`, `ImmediateAtlasGenerator.cs`, `GeneratorAttributes.cs`, `BitmapAtlasStorage.cs`, `BitmapBlit.cs`, `Remap.cs`, `Types.cs` (17 files); `Msdfgen.Extensions/FontLoader.cs` (1 file). 16 are byte-identical to the source; `FontLoader.cs` (explicit `System.Collections.Generic` using; C# 12 collection expression replaced) and `Types.cs` (C# 12 primary-constructor struct `GeneratorProgress` replaced by an explicit constructor; one malformed-XML doc `&` escaped) carry documented adaptations and prominent modification-notice headers. Excluded from the alpha's vendored set: `JsonExporter.cs` (Newtonsoft.Json) and `ImageSaver.cs` (ImageSharp) by the alpha itself; `CsvExporter.cs`/`FntExporter.cs` by this migration (unused metadata exporters; `FntExporter.cs` additionally uses C# 11/12 syntax).
- Conveyed form: Heretical Solutions' adapted managed C# source under `modules/MSDF.Baking.MsdfSharp/src/HereticalSolutions.MSDF.Baking.MsdfSharp/ThirdParty/MsdfGenSharp/`, compiled into `HereticalSolutions.MSDF.Baking.MsdfSharp.dll` (namespaces `MsdfAtlasGen`/`Msdfgen.Extensions` preserved). **No MSDF-Sharp NuGet package, DLL, or native library is vendored or tracked**; the msdfgen core is consumed as the `MSDF-Sharp.Core` 1.0.2 NuGet and FreeType as the `FreeTypeSharp` 3.0.1 NuGet (see "Runtime third-party package dependencies" above).
- The upstream repository root contains no `NOTICE` or `NOTICE.md`; the alpha project's `Assets/ThirdParty/MsdfGenSharp/NOTICE.md` is a vendoring note, not an upstream notice, and is superseded by these records.

## Shared module test-only dependencies

The following packages are restored solely for the Math, Logging.Interfaces, Asynchronous, Allocations, Logging, DI, LifetimeManagement, Builders, Stateful, DAG, Random, UUID.Generation, TextEnrichers, Metadata, Blackboard, Bags, BidirectionalMaps, MVVM, SpacePartitioning, FloatingOrigin, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, and Readline test projects. They are not dependencies of the runtime packages and are not published in their NuGet packages. Exact versions and hashes are locked in each module's `packages.lock.json` files.

| Dependency | Version | Role | License/notice |
|---|---|---|---|
| Microsoft.NET.Test.Sdk | 17.14.1 | Direct test SDK | MIT; [license](licenses/Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt), [bundled notices](licenses/Microsoft.NET.Test.Sdk-17.14.1-THIRD-PARTY-NOTICES.txt) |
| Microsoft.CodeCoverage | 17.14.1 | Test SDK transitive | MIT; [license](licenses/Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt), [bundled notices](licenses/Microsoft.CodeCoverage-17.14.1-THIRD-PARTY-NOTICES.txt) |
| Microsoft.TestPlatform.ObjectModel | 17.14.1 | Test SDK transitive | MIT; [license](licenses/Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt) |
| Microsoft.TestPlatform.TestHost | 17.14.1 | Test SDK transitive | MIT; [license](licenses/Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt), [bundled notices](licenses/Microsoft.NET.Test.Sdk-17.14.1-THIRD-PARTY-NOTICES.txt) |
| NUnit | 3.14.0 | Direct test framework | MIT; [license](licenses/NUnit-3.14.0-LICENSE.txt), [notices](licenses/NUnit-3.14.0-NOTICES.txt) |
| NUnit3TestAdapter | 4.6.0 | Direct test adapter | MIT; [license](licenses/NUnit3TestAdapter-4.6.0-LICENSE.txt) |
| NETStandard.Library | 2.0.0 | NUnit transitive | MIT; [license](licenses/NETStandard.Library-2.0.0-LICENSE.txt) |
| Microsoft.NETCore.Platforms | 1.1.0 | NETStandard.Library transitive | Microsoft .NET Library terms, not SPDX MIT; [license](licenses/Microsoft.NETCore.Platforms-1.1.0-LICENSE.txt) |
| Newtonsoft.Json | 13.0.3 | TestHost transitive | MIT; [license](licenses/Newtonsoft.Json-13.0.3-LICENSE.txt) |
| System.Collections.Immutable | 8.0.0 | Test platform transitive | MIT; [license](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt) |
| System.Reflection.Metadata | 8.0.0 | Test platform transitive | MIT; [license](licenses/Microsoft.NET-Libraries-8.0.0-LICENSE.txt) |

Sources and the full license-text index are in [licenses/README.md](licenses/README.md). The bundled TestHost/CodeCoverage notices also preserve Mono.Cecil 0.11.3 (MIT) and NuGet.Client 6.8.0.117 (Apache-2.0) attribution for those tools. No local modifications were made to third-party packages.

If a future package redistributes test tooling rather than merely invoking it during validation, its distribution and notice obligations must be reassessed separately.

## Inventory policy

Every module import must update this inventory and the [migration dependency/license ledger](docs/migration/third-party-ledger.md) in the same change. Only dependencies actually used by imported projects belong here; the Unity source repository's global NuGetForUnity installation is not a product dependency declaration.

For each direct and relevant transitive dependency, record exact version/revision, source URL and dependency form, SPDX identifier when confidently applicable, license/notice locations, local modifications, distributed files, attribution/source-availability obligations, and whether the dependency is build-only, linked, redistributed, native, or test-only.

Do not infer compliance from a license name alone, and do not copy a dependency or binary until its provenance and obligations have been reviewed.

## Pending migration candidates

The ledger separately records future source-audit candidates. Those are **not current product dependencies or verified redistribution approvals**.
