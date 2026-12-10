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
  `[13.0.3]` (exact-only) in the root `Directory.Packages.props` and declared **only** in
  `modules/Persistence/src/HereticalSolutions.Persistence.JSON` — the smallest project that
  consumes it. No contracts package, core package, or TypeConversion package carries it.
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
