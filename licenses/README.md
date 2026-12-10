# Dependency License Texts

This directory records license and notice evidence for dependencies actually used by the product. It does not vendor their binaries or relicense them under the product's MIT license.

The [third-party notices](../THIRD_PARTY_NOTICES.md) identify which packages use these texts and whether they are test-only or distributed. The [migration ledger](../docs/migration/third-party-ledger.md) separately tracks future candidates that have not been imported.

## SpacePartitioning adapted-source licenses

| File | Upstream revision | SHA-256 |
|---|---|---|
| `BepuPhysics2-LICENSE.txt` | `c230dd1178d6f481d8b3f03c0f595f8ad910b725` | `4cd13f7a31e98f51c4fb960a115e9a9ab9c42284ca5d5c9b5ccbcf322de45bfd` |
| `Box2D-LICENSE.txt` | `956ce4e1e8acddd05a21102629e268ff9321ec50` | `68a3e676d7e94093b102d5cba0d4e04af812040d6f230c3db67a6664574e43d2` |

These texts accompany attributed managed source, not third-party NuGet packages or compiled third-party libraries. Exact upstream source hashes and the retrospective-pin limitation are recorded in the module migration manifest.

## Shared module test-only dependency evidence

| Dependency | Exact resolved version | Source | License/notice evidence |
|---|---|---|---|
| Microsoft.NET.Test.Sdk | 17.14.1 | https://github.com/microsoft/vstest | [MIT](Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt); [bundled TestHost notices](Microsoft.NET.Test.Sdk-17.14.1-THIRD-PARTY-NOTICES.txt) |
| Microsoft.CodeCoverage | 17.14.1 | https://github.com/microsoft/vstest | [MIT](Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt); [bundled notices](Microsoft.CodeCoverage-17.14.1-THIRD-PARTY-NOTICES.txt) |
| Microsoft.TestPlatform.ObjectModel | 17.14.1 | https://github.com/microsoft/vstest | [MIT](Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt) |
| Microsoft.TestPlatform.TestHost | 17.14.1 | https://github.com/microsoft/vstest | [MIT](Microsoft.NET.Test.Sdk-17.14.1-LICENSE.txt); [bundled notices](Microsoft.NET.Test.Sdk-17.14.1-THIRD-PARTY-NOTICES.txt) |
| NUnit | 3.14.0 | https://github.com/nunit/nunit/tree/v3.14.0 | [MIT](NUnit-3.14.0-LICENSE.txt); [historical notices](NUnit-3.14.0-NOTICES.txt) |
| NUnit3TestAdapter | 4.6.0 | https://github.com/nunit/nunit3-vs-adapter/tree/V4.6.0 | [MIT](NUnit3TestAdapter-4.6.0-LICENSE.txt) |
| NETStandard.Library | 2.0.0 | https://github.com/dotnet/standard | [MIT](NETStandard.Library-2.0.0-LICENSE.txt) |
| Microsoft.NETCore.Platforms | 1.1.0 | https://dot.net/ | [Microsoft .NET Library terms](Microsoft.NETCore.Platforms-1.1.0-LICENSE.txt); not an SPDX MIT license |
| Newtonsoft.Json | 13.0.3 | https://github.com/JamesNK/Newtonsoft.Json | [MIT](Newtonsoft.Json-13.0.3-LICENSE.txt) |
| System.Collections.Immutable | 8.0.0 | https://dot.net/ | [MIT](Microsoft.NET-Libraries-8.0.0-LICENSE.txt) |
| System.Reflection.Metadata | 8.0.0 | https://dot.net/ | [MIT](Microsoft.NET-Libraries-8.0.0-LICENSE.txt) |

The TestHost and CodeCoverage notices also identify Mono.Cecil 0.11.3 (MIT) and NuGet.Client 6.8.0.117 (Apache-2.0) as components of those test tools. Their supplied notices are preserved above. They are not dependencies or contents of the `HereticalSolutions.Math` runtime package.

Exact package hashes and dependency relationships are locked in the Math, Logging.Interfaces, Asynchronous, Allocations, Logging, DI, LifetimeManagement, Builders, Stateful, DAG, Random, UUID.Generation, TextEnrichers, Metadata, Blackboard, Bags, BidirectionalMaps, MVVM, SpacePartitioning, FloatingOrigin, Frustum, Volumes, Grid, Culling, Particles, Networking.FileTransfer, and Readline test `packages.lock.json` files. No test dependency is included in the runtime NuGet packages.
