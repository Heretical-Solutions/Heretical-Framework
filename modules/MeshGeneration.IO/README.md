# HereticalSolutions.MeshGeneration.IO

Mesh file IO for the mesh generation family: one engine-independent package over
the `HereticalSolutions.MeshGeneration.Interfaces` interchange currency
(`MeshData`), with an assimp-backed backend for the broad format surface and
hand-rolled fallback writers that need no native dependency.

## Overview

- **Package:** `HereticalSolutions.MeshGeneration.IO` (`net10.0`, `0.1.0-alpha.1`).
- **Surface:** the `IMeshExporter` / `IMeshImporter` / `IMeshIOFactory` contracts
  and the `EMeshFormat` enum, the `AssimpBootstrap` native-availability probe, the
  assimp exporter/importer, the fallback writer suite (OBJ, binary + ASCII STL,
  PLY), and the `MeshIOFactory` facade that picks the backend.
- **Backends:** assimp (OBJ, STL, PLY, glTF2, FBX, Collada export; assimp's
  importer surface for import) when the native binary resolves, and the
  hand-rolled fallback writers (OBJ/STL/PLY) when it does not. Import requires
  the native library; export and fallback writing do not.
- **Dependencies:** `HereticalSolutions.MeshGeneration.Interfaces` (first-party;
  `MeshData` reached through the parent namespace) and `Silk.NET.Assimp`
  `[2.23.0]` exact (third-party managed binding; its declared native dependency
  `Ultz.Native.Assimp` 6.0.2 conveys the assimp natives as the packages' runtimes
  assets — no hand-copied binaries). See
  [THIRD_PARTY_NOTICES.md](../../THIRD_PARTY_NOTICES.md) and the module dossier.

## What's inside

```text
modules/MeshGeneration.IO/
├── README.md
├── migration.json                       # exact provenance + declared closure
├── src/HereticalSolutions.MeshGeneration.IO/
│   ├── HereticalSolutions.MeshGeneration.IO.csproj
│   ├── packages.lock.json
│   ├── EMeshFormat.cs                   # format enum mapped to assimp format ids
│   ├── IMeshIO.cs                       # exporter/importer/factory contracts
│   ├── MeshIOFactory.cs                 # backend-selection facade
│   ├── Assimp/
│   │   ├── AssimpBootstrap.cs           # one-time native availability probe
│   │   ├── AssimpMeshExporter.cs        # assimp scene assembly + aiExportScene
│   │   └── AssimpMeshImporter.cs        # assimp scene → MeshData[]
│   └── Fallback/
│       ├── FallbackMeshExporter.cs      # routes to the fallback writers
│       └── FallbackMeshWriters.cs       # OBJ / binary+ASCII STL / PLY, BCL only
└── tests/HereticalSolutions.MeshGeneration.IO.Tests/
    ├── HereticalSolutions.MeshGeneration.IO.Tests.csproj
    ├── packages.lock.json
    └── IOandFallbackTests.cs            # the 7 imported source tests
```

## Public surface

```csharp
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.MeshGeneration.IO;

MeshData mesh = new MeshFactory().Generate(EPrimitive.Box);

// Backend selection: assimp when the native resolves, fallback writers otherwise.
IMeshIOFactory io = new MeshIOFactory();
bool native = io.IsNativeAvailable;              // cached one-time probe
IMeshExporter exporter = io.CreateExporter();    // assimp or fallback
exporter.Export(mesh, "box.obj", EMeshFormat.Obj);

// Fallback writers never require the native (OBJ/STL/PLY only):
io.CreateFallbackExporter().Export(mesh, "box.stl", EMeshFormat.Stl);

// Import requires the assimp native; it throws when unavailable:
IMeshImporter importer = io.CreateImporter();
MeshData[] imported = importer.Import("box.obj");
```

## Dependencies

| Dependency | Form |
|---|---|
| `HereticalSolutions.MeshGeneration.Interfaces` | first-party ProjectReference (`MeshData`) |
| `Silk.NET.Assimp` `[2.23.0]` | third-party PackageReference (exact; managed binding) |
| `Silk.NET.Core` 2.23.0, `Silk.NET.Maths` 2.23.0, `Ultz.Native.Assimp` 6.0.2, `Microsoft.Extensions.DependencyModel` 9.0.9, `Microsoft.DotNet.PlatformAbstractions` 3.1.6 | transitive closure of `Silk.NET.Assimp` (measured from the committed lock) |
| BCL (`System`, `System.Numerics`, `System.Runtime.InteropServices`) | inbox on `net10.0` |

The source asmdef additionally listed `Heretical.Math`, `Silk.NET.Maths`,
`Heretical.Logging.Interfaces`, and the legacy `Core` umbrella; a body-level
census found no type from any of them in the landed files (the `Silk.NET.Maths`
types arrive transitively through `Silk.NET.Assimp` and are not named by the
module body), so none is declared (minimal-reference closure). The source DI
binder is deferred with the family's other binders.

## Using the package

From a project that references the produced package:

```xml
<PackageReference Include="HereticalSolutions.MeshGeneration.IO" Version="0.1.0-alpha.1" />
```

The assimp natives resolve from the declared packages' `runtimes` assets
(`Ultz.Native.Assimp` carries linux-x64/arm64, win-x64/x86/arm64, osx-x64/arm64,
linux-arm). On a host where the native does not resolve,
`AssimpBootstrap.IsNativeAvailable` caches `false`: export falls back to the
hand-rolled writers and import throws `InvalidOperationException` — the
source's designed degradation, pinned by the imported tests (they `Assert.Ignore`
the assimp cases when the native is absent).

## Verification

```bash
dotnet restore modules/MeshGeneration.IO/tests/HereticalSolutions.MeshGeneration.IO.Tests \
  --locked-mode
dotnet build modules/MeshGeneration.IO/tests/HereticalSolutions.MeshGeneration.IO.Tests \
  -c Release --no-restore
dotnet test modules/MeshGeneration.IO/tests/HereticalSolutions.MeshGeneration.IO.Tests \
  -c Release --no-build --framework net10.0
python3 eng/verify-module.py modules/MeshGeneration.IO
```

The imported suite is 7 NUnit tests (`IOandFallbackTests`): 4 fallback-writer
tests (OBJ text structure, binary STL header/count, ASCII STL, PLY header) and
3 assimp tests (file round-trip, OBJ export geometry/normals, in-memory blob
round-trip) that ignore themselves when the native is absent. See the module
dossier and its verification evidence for the actual run.

## Provenance and dossier

- Dossier: [docs/migration/modules/meshgeneration-io.md](../../docs/migration/modules/meshgeneration-io.md)
  with the verification evidence beside it.
- `migration.json` records the exact source revision
  (`e095e8099479b0028f83e968934f43380af4cd0d`), the original and target paths,
  the per-file SHA-256 hashes (transformed targets flagged with their own hash),
  the declared package closure, and the authored files.
- Source folder at the pin: `Assets/Scripts/Framework/Mesh generation.IO` (+
  `Mesh generation.IO.Tests`). The source namespace is already unversioned; the
  only generation-suffixed token in the folder sits in the deferred DI binder
  (excluded).

## Limitations

- The module ships **binder-less**: the source
  `DI/MeshGenerationIOBinder.cs` registers `IMeshIOFactory` → `MeshIOFactory`
  through the generation-suffixed DI binder namespace and is deferred to a
  future `modules/MeshGeneration.IO.DI/` module; the binder retarget is
  recorded in the dossier.
- `PersistenceMeshIO.cs` (the experimental `MeshData` ↔ `byte[]` round-trip over
  `MemoryStreamMedium`) is **excluded** from this landing: the source marks it
  experimental, the source IO asmdef declares no Persistence reference (its
  coupling was implicit), and the merged `MemoryStreamMedium` lives only in
  `HereticalSolutions.Persistence` (impl), whose sixteen-package
  first-party closure (itself plus fifteen transitive dependencies) would land
  for one untested file. See the dossier for the rationale and the
  recorded follow-up.
- The fallback writers support OBJ/STL/PLY only; every other format needs the
  assimp native. The fallback OBJ writer emits `f a/a/a` face references (one
  index for position, normal, and UV), which is exact only while a mesh's
  position/normal/UV arrays stay index-parallel — recorded in the dossier as a
  carried source sharp edge, not fixed.
- Import is assimp-only by design (`IMeshImporter` throws without the native);
  there is no fallback importer in the source.
- Consumer-package cases are deferred (third-party closure): the verify-module
  consumer feed cannot resolve `Silk.NET.Assimp` from the local artifacts-only
  feed (DearImGui/SoLoud precedent). The module's own test project restores
  from the repository feed and covers the package closure.

## Not covered here

- `MeshGeneration.Unity` (the UPM adapter with `MeshDataConverter`) — a separate
  future module.
- `MeshGeneration.IO.DI` (the deferred binder) — a separate future module.
- The `Ultz.Native.Assimp` native package is **not** declared separately: it
  arrives transitively through `Silk.NET.Assimp` 2.23.0 (its declared native
  dependency), exactly as `Ultz.Native.SDL` does for DearImGui. No separate
  native declaration or hand-copied binary is involved.