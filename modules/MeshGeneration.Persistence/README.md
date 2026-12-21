# HereticalSolutions.MeshGeneration.Persistence

MeshData byte-array persistence for the mesh generation family: one
engine-independent package that round-trips `MeshData` through the
Persistence package's `MemoryStreamMedium` and runs assimp's in-memory API
over the resulting byte array — the "load from / into byte array and use
assimp on that byte array" path, with no filesystem involved.

## Overview

- **Package:** `HereticalSolutions.MeshGeneration.Persistence` (`net10.0`,
  `0.1.0-alpha.1`).
- **Surface:** the `PersistenceMeshIO` static class —
  `SerializeToBytes` / `DeserializeFromBytes` (the raw-array binary
  round-trip over `MemoryStreamMedium`) and `ImportFromBytes` /
  `ExportToBytes` (assimp in-memory import/export of mesh file content on a
  byte array).
- **Origin:** the experimental `PersistenceMeshIO.cs` deferred from the
  `MeshGeneration.IO` landing (PR #154), landed as this isolated package per
  the owner decision of 2026-12-20. It is a MeshGeneration-family persistence
  satellite (the `<Domain>.Persistence` convention of `Repositories.Persistence`
  and `ProceduralEnums.Persistence`), not a Persistence-family serializer
  format package.
- **Dependencies:** `HereticalSolutions.MeshGeneration.Interfaces`
  (`MeshData`), `HereticalSolutions.MeshGeneration.IO`
  (`AssimpBootstrap` / `AssimpMeshExporter` / `EMeshFormat`),
  `HereticalSolutions.Persistence` (`MemoryStreamMedium`), and
  `Silk.NET.Assimp` `[2.23.0]` exact (third-party managed binding; its
  declared native dependency `Ultz.Native.Assimp` 6.0.2 conveys the assimp
  natives as the packages' runtimes assets — no hand-copied binaries). See
  [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md) and the module
  dossier.

## What's inside

```text
modules/MeshGeneration.Persistence/
├── README.md
├── migration.json                       # exact provenance + declared closure
├── src/HereticalSolutions.MeshGeneration.Persistence/
│   ├── HereticalSolutions.MeshGeneration.Persistence.csproj
│   ├── packages.lock.json
│   └── PersistenceMeshIO.cs             # the migrated file (D-015 retarget)
└── tests/HereticalSolutions.MeshGeneration.Persistence.Tests/
    ├── HereticalSolutions.MeshGeneration.Persistence.Tests.csproj
    ├── packages.lock.json
    └── PersistenceMeshIOTests.cs        # authored round-trip/layout tests
```

## Public surface

```csharp
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.Persistence;

MeshData mesh = new MeshFactory().Generate(EPrimitive.Box);

// Raw-array binary round-trip over the memory medium (no assimp, no native):
byte[] bytes = PersistenceMeshIO.SerializeToBytes(mesh);
MeshData restored = PersistenceMeshIO.DeserializeFromBytes(bytes);

// assimp in-memory import/export on a byte array (requires the native):
MeshData[] imported = PersistenceMeshIO.ImportFromBytes(fileContentBytes, "obj");
byte[] blob = PersistenceMeshIO.ExportToBytes(mesh, EMeshFormat.Obj);
```

## Dependencies

| Dependency | Form |
|---|---|
| `HereticalSolutions.MeshGeneration.Interfaces` | first-party ProjectReference (`MeshData`, reached through the parent namespace) |
| `HereticalSolutions.MeshGeneration.IO` | first-party ProjectReference (`AssimpBootstrap`, `AssimpMeshExporter`, `EMeshFormat`) |
| `HereticalSolutions.Persistence` | first-party ProjectReference (`MemoryStreamMedium` — impl package; the heavy closure the deferral existed to isolate, owner-approved) |
| `Silk.NET.Assimp` `[2.23.0]` | third-party PackageReference (exact; named directly by the file body) |
| `Silk.NET.Core` 2.23.0, `Silk.NET.Maths` 2.23.0, `Ultz.Native.Assimp` 6.0.2, `Microsoft.Extensions.DependencyModel` 9.0.9, `Microsoft.DotNet.PlatformAbstractions` 3.1.6 | transitive closure of `Silk.NET.Assimp` (measured from the committed lock) |
| BCL (`System`, `System.IO`, `System.Numerics`, `System.Text`) | inbox on `net10.0` |

Body-level census: the file names no type from `HereticalSolutions.Math`
(bounds types never appear here), `Silk.NET.Maths` (the assimp bindings use
`System.Numerics` on net10.0), or any Logging/Core/DI package, so none is
declared (minimal-reference closure). `MeshFactory` (the `MeshGeneration`
impl) is referenced by the test project only, for the assimp round-trip
fixture.

## Using the package

From a project that references the produced package:

```xml
<PackageReference Include="HereticalSolutions.MeshGeneration.Persistence" Version="0.1.0-alpha.1" />
```

The assimp natives resolve from the declared packages' `runtimes` assets
(`Ultz.Native.Assimp` carries linux-x64/arm64, win-x64/x86/arm64, osx-x64/arm64,
linux-arm). On a host where the native does not resolve,
`AssimpBootstrap.IsNativeAvailable` caches `false` and both assimp paths throw
`InvalidOperationException` — the same designed degradation as
`HereticalSolutions.MeshGeneration.IO`; the medium round-trip never needs the
native.

## Verification

```bash
dotnet restore modules/MeshGeneration.Persistence/tests/HereticalSolutions.MeshGeneration.Persistence.Tests \
  --locked-mode
dotnet build modules/MeshGeneration.Persistence/tests/HereticalSolutions.MeshGeneration.Persistence.Tests \
  -c Release --no-restore
dotnet test modules/MeshGeneration.Persistence/tests/HereticalSolutions.MeshGeneration.Persistence.Tests \
  -c Release --no-build --framework net10.0
python3 eng/verify-module.py modules/MeshGeneration.Persistence
```

The authored suite is 8 NUnit tests: 6 medium-path tests (full-attribute exact
round-trip, positions-only null preservation, empty mesh, exact binary layout
pin, forged-triangle-count adversarial pin, empty-input pin) and 2 assimp
in-memory tests — all executed green. The OBJ-content import test and the
`ExportToBytes` → `ImportFromBytes` round-trip both pass; the round-trip's
first execution originally crashed the test host on a carried native defect in
the landed `MeshGeneration.IO` blob export path, since fixed (see Limitations
and the dossier). Both assimp tests ignore themselves when the native is
absent. See the module dossier for the actual run.

## Provenance and dossier

- Dossier:
  [docs/migration/modules/meshgeneration-persistence.md](../../docs/migration/modules/meshgeneration-persistence.md)
  with the deferral history in
  [docs/migration/modules/meshgeneration-io.md](../../docs/migration/modules/meshgeneration-io.md).
- `migration.json` records the exact source revision
  (`e095e8099479b0028f83e968934f43380af4cd0d`), the original and target paths,
  the per-file SHA-256 hashes (the transformed target carries its own hash),
  the D-015 rename map, the declared package closure, and the authored files.
- Source file at the pin:
  `Assets/Scripts/Framework/Mesh generation.IO/PersistenceMeshIO.cs` (carved
  out of the `Mesh generation.IO` folder; the rest of that folder is governed
  by the `MeshGeneration.IO` manifest).

## Limitations

- The source marks this path experimental (its PROGRESS.md lists
  `ExportToBlob` as untested; the D-049 rewrite moved that debugging history
  out of the shipped docs and into the dossier). This landing gives
  `ImportFromBytes` and `ExportToBlob` their first executed test coverage —
  both green (the blob export's first execution originally crashed the host
  on a carried native defect, since fixed; see the next bullet).
- **Carried native defect (fixed 2026-12-20):** `ExportToBytes` originally
  crashed the process (native SIGSEGV) on net10.0 + Silk.NET.Assimp 2.23.0 /
  assimp 6.0.2 because the landed `AssimpMeshExporter.ExportToBlobUnsafe`
  scene assembly set `MNumMaterials = 0` and left `MMaterials` null, while the
  file-export path in the same class documents and applies the default-material
  workaround for assimp's OBJ exporter segfault. A two-process probe confirmed
  the mechanism (no-material = SIGSEGV; one default material = valid OBJ
  blob). The owner-approved behavior fix landed in the `MeshGeneration.IO`
  module — `ExportToBlobUnsafe` now mirrors the file-export workaround — and
  the formerly ignored round-trip test was re-enabled and passes.
- Carried source sharp edges, recorded rather than fixed (behavior preserved):
  the deserializer trusts its header (a forged count can throw during
  allocation — pinned by the adversarial test), `SerializeToBytes`
  dereferences `Indices` unconditionally, a null `Vertices` mesh serializes as
  `vertCount = 0` and deserializes as an empty (non-null) array, and assimp
  import skips non-triangle faces.
- `ExportToBytes` writes the blob through `MemoryStreamMedium.Write`, which
  replaces the medium content, so the returned buffer is exactly the assimp
  blob (the medium hop is a pass-through by design).
- Consumer-package cases are deferred (third-party closure): the verify-module
  consumer feed cannot resolve `Silk.NET.Assimp` from the local artifacts-only
  feed (MeshGeneration.IO/DearImGui precedent). The module's own test project
  restores from the repository feed and covers the package closure.
- No Unity adapter ships here; in-editor verification of the persistence path
  is a pending owner action (see the dossier).