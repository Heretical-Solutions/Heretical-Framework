# Unity 7 CoreCLR, NuGet, and UPM plan

Status: **experiment evidence reviewed; build-time projection tooling implemented; no Unity package, dependency, or player-platform support is claimed yet.** This plan is independent of routine module import and does not authorize migrating another module.

**D-103 owner update (2026-12-07):** engine-independent packages target **`net10.0` only**, superseding D-094's three-target policy and D-077's three-target baseline, and all canonical `.Unity` families should eventually migrate after priority modules/deferred work are complete. The two-TFM statements below describe the audited state before that migration, not the desired final target. Use the dual legacy/CoreCLR profile strategy documented in the development repository; do not mix the two Unity codebases or load duplicate public types. Unity execution still requires the owner-provided project/MCP and actual Unity/player tests.

## 1. What the experiment establishes

The owner supplied and this review inspected:

`/SSD1/Repositories/Unity/Heretical Solutions/Heretical Unity CoreCLR Project`

The project records Unity `7000.0.0a22`, uses a CoreCLR editor, and contains a JoltPhysicsSharp proof with MonoBehaviours, scene/probe code, managed assembly, and native libraries. It is the designated Unity compatibility sandbox.

The Jolt proof is useful evidence that a `net10.0` managed binding can operate in this editor. It is **not** evidence for player builds, all platforms, IL2CPP/AOT, clean UPM consumption, production support, or every .NET 10 library.

Unity's current official 7.0 documentation and October 2026 CoreCLR update still describe the supported API compilation surface as **.NET Standard 2.1 and C# 9**, with .NET 10/C# 14 migration ongoing. The documentation's managed-plugin table does not generally list .NET Core/.NET 10 as supported. We therefore distinguish the successful local experiment from Unity's supported API contract.

Relevant primary references:

- <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support>
- <https://docs.unity.com/en-us/engine/7000.0/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-incompatible-api>
- <https://discussions.unity.com/t/coreclr-scripting-and-net-update-october-2026/1738338>

## 2. SDK versus target framework

The Framework SDK policy remains `10.0.301` minimum with `latestFeature`; the CI image pins that SDK. This is a **build toolchain** choice and does not require changing every library target.

Current engine-independent packages and test hosts target `net10.0` only (D-103). Unity 7+ CoreCLR consumes these through the build-time UPM projection; the legacy Mono netstandard2.1 profile is no longer a package target.

New Unity 7+ CoreCLR adapters may use `net10.0` dependencies after their dossier records the experiment and required platform evidence. **Do not carry forward Mono-only retrofits merely because an older Unity project used them.** New UPM work need not support legacy Mono unless explicitly required.

The coordinated TFM change was executed as an explicit, owner-authorized product decision (D-103, 2026-12-07), not as a side effect of an SDK/toolchain PR:

- The netstandard2.1 and net8.0 targets were removed from every engine-independent package and test host, leaving `net10.0` only.
- Unity 7+ CoreCLR adapters consume the `net10.0` packages through the build-time UPM projection (net10.0 profile).
- A Unity project consumes exactly one selected profile per dependency graph. Do not load two builds of the same assembly simultaneously.

## 3. UPM dependency architecture

NuGetForUnity's TFM trimming is not the dependency model for new Unity 7 CoreCLR packages. Do not fork it or download arbitrary NuGet packages in consumer editor code.

Instead, use **build-time NuGet-to-UPM projection**:

1. A module dossier defines the exact, reviewed NuGet dependency graph, selected TFM, native RIDs, package hashes, licenses, and source provenance.
2. `eng/pack-unity-dependencies.py` reads only local exact `.nupkg` files and a complete lock manifest. It does not resolve latest versions or access a feed.
3. Each exact NuGet package becomes a content-only UPM package containing the selected managed assembly, chosen RID-specific native files, original nuspec, license/readme notices, deterministic `.meta` files, and per-file SHA-256 evidence.
4. `package.json` dependencies link those UPM projections. Shared dependencies are installed once by UPM instead of being copied into every Unity adapter.
5. Unity adapters remain ordinary UPM source packages with `package.json`, asmdefs, `Runtime/`, `Editor/`, and tests. Their first-party `.meta`/GUIDs are retained. Generated NuGet projections use deterministic path-based GUIDs.
6. Output is restricted to ignored `artifacts/`. No generated DLL, native library, UPM tarball, or cache is committed to the Framework repository.

Example lock shape (schema, not an approved dependency):

```json
{
  "schemaVersion": 1,
  "tfm": "net10.0",
  "unity": "7000.0",
  "packages": [
    {
      "id": "Example",
      "version": "1.0.0",
      "nupkg": "Example.1.0.0.nupkg",
      "sha256": "<64 lowercase hex characters>",
      "upmName": "com.hereticalsolutions.dependencies.example",
      "upmVersion": "0.1.0-alpha.1",
      "dependencies": ["Example.Native"],
      "rids": []
    }
  ]
}
```

Build locally:

```bash
python3 eng/pack-unity-dependencies.py <lock.json> \
  --output artifacts/upm/<dependency-set>
eng/verify-unity-packaging.sh
```

The tool supports explicit `net10.0` selection only. It fails instead of silently choosing another TFM, accepting an unhashed package, omitting a requested RID, or following an unknown/cyclic dependency. Its initial importer profile supports **Linux x64 editor/player only**; other RIDs are rejected until their exact Unity importer settings and consumer behavior are tested. Managed `.meta` generation follows the reviewed net10 editor experiment (Any-player enabled, duplicate Editor import disabled); this is not a universal Unity compatibility guarantee.

### Distribution

Local `.tgz` packages are the first consumer-test mechanism. For normal UPM resolution, evaluate a scoped npm-compatible UPM registry (including GitHub Packages' npm registry) in a separate publication decision. GitHub's **NuGet** registry is not a UPM registry, and a Git URL to a source folder cannot contain ignored generated payload.

UPM publication, registry credentials, package visibility, and version policy remain separate manual decisions. The generator is not a publication step and does not run during ordinary package validation except for its synthetic tests.

## 4. Native libraries and Unity-specific risks

CoreCLR does not eliminate native interop. Each adapter must still prove:

- Exact managed-binding/native ABI pairing and package/source hashes.
- Explicit supported RIDs and architectures; no unsupported platform implied by a broad package file list.
- Correct PluginImporter inclusion/exclusion and no duplicate editor load of the same native library.
- Player inclusion and absolute-path/native-loader behavior in the actual UPM layout, not only under `Assets/`.
- Editor code reload/ALC teardown: release native handles, callbacks, timers, static delegates, jobs, and long-lived references so old user assemblies can unload.
- No managed callback on an unattached native worker thread; marshal work deliberately to the Unity main thread or use the library's supported interop mechanism.
- GC pinning and native pointer lifetimes. Reflection into private binding internals is fragile and version-specific; do not treat an experimental fixup as a general supported API.
- IL2CPP/AOT compatibility, dynamic-code restrictions, linker/trimming preservation, and runtime-generated code separately from CoreCLR JIT.
- Android ABI/page alignment, Apple signing/notarization, Windows architecture, and platform loader dependencies as applicable.
- EditMode/PlayMode tests, clean UPM consumer, player smoke tests, and visual/behavioral evidence for every claimed platform.

## 5. Jolt evidence

The reviewed proof uses:

| Package | Exact version | Evidence |
|---|---|---|
| `JoltPhysicsSharp` | `2.26.0` | Official `.nupkg` SHA-256 `a7c36efbe9714815cfc301b03b53fe1a6c6160da7c342e6e35c4060f12257282`; `lib/net10.0/JoltPhysicsSharp.dll`; nuspec repository commit `553cf80e24e4d155b6e78b6c38799527115304d2` |
| `JoltPhysics.Native` | `1.3.0` | Declared by the binding nuspec; official `.nupkg` SHA-256 `2b5ff99b027575b78309f109f0f54b1faa41e67591b06b618461cfc75019ca36`; source repository `amerkoleci/joltc` at the same reviewed commit |

The managed package did not contain the `.so` because the native payload is in its **transitive native package**, not because CoreCLR requires hand-built replacements. The proof project's four native files match the official native package byte-for-byte:

| Proof path | Official package path | SHA-256 |
|---|---|---|
| `windows/joltc.dll` | `runtimes/win-x64/native/joltc.dll` | `2df8e823a82fcba0e5fcf33f0e162760ce88c1bde481436a36a356c478f17844` |
| `linux/libjoltc.so` | `runtimes/linux-x64/native/libjoltc.so` | `1accf71dc32c4125c161c989af26d1edac9c8361ad7b3da0ef23b55ec5d43232` |
| `linux-arm64/libjoltc.so` | `runtimes/linux-arm64/native/libjoltc.so` | `ee6bc8bd85b2faac0d74094d97443a35e73604d60a1fc203788a831ce9b78e6a` |
| `macos/libjoltc.dylib` | `runtimes/osx/native/libjoltc.dylib` | `ad00673d2597313468e6b7f521c90be3084431bab6defd13198a08fd94612739` |

The official native package also contains Android and Windows ARM64/double-precision variants. They are **not automatically supported**; select only reviewed/tested RIDs and match the binding's precision/ABI configuration.

This evidence does not import Jolt into the Framework or approve the sandbox adapter unchanged. A future Physics.Jolt dossier must still capture the binding and native licenses/notices, managed dependency closure, supported RIDs, native loading, and Unity tests.

## 6. Retrofit/rework policy

Evaluate each Unity-specific module separately. **Do not rewrite from the ground up by default**, and do not copy an old hand-built dependency merely because it exists in the source repository.

| Candidate | Approach |
|---|---|
| Jolt physics | Prefer the exact official binding/native packages demonstrated in CoreCLR. Port or redesign only the Unity adapter/composition surface. The proof project contains custom loader, importer configuration, proc-global pinning, and worker-thread callback workarounds; audit each before promotion. Use a separate Physics.Jolt dossier/PR with native and Unity tests. |
| MSDF / MSDFV2 baking | Audit the exact MSDF-Sharp binding, msdfgen, and FreeType package/source/license provenance before import. The existing ledger marks the binding license unresolved. Keep first-party layout/mesh/rendering separate from optional baking backends. Use maintained upstream packages when suitable; if no adequate package exists, create a separately versioned, reproducible binding/native package rather than copying DLLs. Do not bundle unrelated shader/layout fixes into the dependency migration. |
| Recast/Detour navigation | Treat support as **unproven** until the exact binding and native sources are audited. CoreCLR does not remove native ABI, determinism, threading, AOT, or platform concerns. Test navmesh generation, query correctness, and target platforms independently before replacing any old compiled fork. |

For each candidate:

1. Prototype against the designated CoreCLR project without committing unreviewed binaries.
2. Prefer maintained exact upstream packages and record their transitive graph.
3. Build/test a small Unity adapter independently of the old source implementation.
4. If accepted, migrate it into the Framework through its own dossier/allowlist/PR with unversioned product naming, correct namespaces/asmdefs, and actual Unity tests.
5. Keep engine-independent contracts separate and preserve .NET consumers through the existing NuGet channel.

The sandbox currently has incomplete namespace/composition integration. That is expected prototype state, not an approved product structure or a reason to bypass module review.

## 7. Implementation and validation boundary

This SDK/toolchain change adds only generic packaging machinery and plan documentation. It does not select Jolt/MSDF/Recast dependencies, change existing TFMs, create a UPM adapter, publish a package, or start a new migration module.

Current tool evidence: twelve synthetic packaging tests pass, including manifest/archive path containment, mixed managed/native TFM rejection, exact Linux x64 importer settings, deterministic tarballs, and complete nuspec/payload hashes. Real official Jolt binding/native nupkgs were projected under ignored artifacts and the selected managed/net10.0 and native/linux-x64 files match the proof project exactly. No generated package was installed into Unity. `verify-unity-packaging` is an ordinary CI step using the pinned SDK/Python image, while actual Unity verification remains a separate trusted environment.

Before a real UPM dependency package is accepted, supplement the helper's synthetic tests with a real clean Unity consumer. Verify generated importer metadata against that exact Unity version and test that managed assemblies and native libraries load in editor and every promised player target. A passing Python packaging test is not Unity verification.
