# WorldStreaming.Unity.Editor — UPM editor adapter module (Unity 7 CoreCLR profile)

Port of the editor-side world-streaming tooling (`WorldStreaming.Unity.Editor`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/WorldStreaming.Unity.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.worldstreaming.unity.editor/   # the actual UPM package root
        ├── package.json
        ├── Editor/                # Editor-platform asmdef + the 13 ported tooling sources
        │   ├── Audit/             # MissingContentAuditor
        │   ├── Baking/            # HlodProxyBakeCore/Baker, ManifestBakeCore/Baker
        │   ├── Menus/             # WorldStreamingMenuItems
        │   ├── Slicing/           # StreamingCellAuthoring, WorldSliceCore, WorldSlicer
        │   └── Windows/           # the three bake/slice windows + StreamingDebuggerWindow
        ├── Tests/
        │   └── EditMode/          # test asmdef + the 3 ported fixtures (30 [Test] methods)
        └── LICENSE.md, README.md
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload. All code is editor-side (the source asmdef is `includePlatforms: ["Editor"]`),
so the package carries an `Editor/` folder instead of `Runtime/`.

## Distribution model (Option C + sibling runtime-adapter co-install)

This module follows the landed Option-C recipe (`docs/migration/upm-distribution.md` §9,
D-105, owner rule 2026-12-12): no vendored DLLs, no NuGet resolution inside UPM. The
consuming project installs the engine-independent NuGet packages
(`HereticalSolutions.WorldStreaming.Interfaces`, `HereticalSolutions.WorldStreaming`,
`HereticalSolutions.SpacePartitioning.Interfaces`, all `0.1.0-alpha.1`) at the project
level first, then this adapter; the asmdef `precompiledReferences` resolve via the
generated `ReferencePath` bridge (`eng/unity-nuget-reference-path.py`).

Unlike the three landed runtime adapters, this package declares one UPM
`dependencies` entry: `com.hereticalsolutions.worldstreaming.unity.coreclr` `0.1.0-alpha.1`
(the runtime WorldStreaming.Unity adapter, landed separately on a sibling branch). The
editor tooling references that adapter's types (`WorldStreamingUnityConversions`,
`WorldStreamerBehaviour`), so co-install is a hard requirement: Unity resolves a
`package.json` dependency only from a UPM registry or an embedded package, so the
consumer supplies the runtime adapter by Git URL or embed. The asmdef's
`references: ["Heretical.WorldStreaming.Unity.CoreCLR"]` assumes the sibling's
campaign-convention assembly name; if the sibling lands a different assembly name,
update that single reference at integration.

## Provenance

- Source: `Assets/Scripts/Framework/WorldStreaming.Unity.Editor/` at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). 13 `.cs` files land
  logic-identical except the D-015 strip (`SpacePartitioningV2` → `SpacePartitioning`,
  8 files / 11 tokens), so target hashes differ from the source pin for those files
  (recorded in `migration.json`).
- 19 `.meta` sidecars are retained byte-identical from the pin (Unity-generated GUIDs,
  uniqueness-verified against every GUID in the repository and the source pin); the
  orphaned `Inspection.meta` (no `Inspection` folder at the pin) is excluded. The 4
  authored metas (`package.json.meta`, `LICENSE.md.meta`, `README.md.meta`,
  `Editor.meta`) carry locally generated 32-hex GUIDs — Unity was unavailable for this
  landing; Unity preserves existing `.meta` GUIDs on import.
- `.meta`/asmdef/package files are listed under `authoredFiles` because
  `eng/import-module.py` snapshots only `.cs`/`.md` sources; the 13 code files are in `files`
  with source and target hashes.
- EditMode test landing (owner-approved Option A, 2026-12-20): the three
  Unity.Editor-coupled fixtures (30 `[Test]` methods) port from
  `Assets/Scripts/Framework/WorldStreaming.Tests/` at the same pin into `Tests/EditMode/`
  under the test asmdef `Heretical.WorldStreaming.Unity.Editor.CoreCLR.Tests` (sibling
  `WorldStreaming.Unity` EditMode pattern). `HlodProxyBakeTests.cs` is byte-identical;
  `ManifestBakeTests.cs`/`WorldSlicerTests.cs` carry only the D-015 using-directive strip
  (2 tokens); the 3 `.cs.meta` sidecars are byte-identical to the pin (pinned GUIDs
  retained). The 4 authored test-landing files (Tests.meta, Tests/EditMode.meta, asmdef +
  meta) carry deterministic path-based GUIDs
  (`sha256("HereticalSolutions.UPM:<package>:<path>")[:32]`, sibling precedent).

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (landed UPM adapter pattern: `eng/verify-module.py` is dotnet-only; local
verification is `eng/verify-unity-packaging.sh`, `eng/release-manifest.py --verify`,
`eng/import-module.py --verify`, GUID-uniqueness, and bridge-consistency checks). The
EditMode test landing (2026-12-20) adds compile-level external proof only (the 30
fixtures compile against the landed `*Core` closure, 0 warnings/0 errors); the adapter-side
validation (package resolution, asmdef bridge, editor compile, and the 30-test EditMode
run under `testables`) requires a real Unity consumer and is recorded as pending owner
action in the dossier (`docs/migration/modules/worldstreaming-unity-editor.md`).

Do not install a legacy Mono profile alongside this CoreCLR profile — none is authored,
and any future one must ship separately under a distinct package id.