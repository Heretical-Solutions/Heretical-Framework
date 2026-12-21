# BlockoutBrush.Unity.Editor — UPM adapter module (Unity 7 CoreCLR profile, editor-only)

Port of the Unity editor-facing blockout-brush integration (`BlockoutBrush.Unity.Editor`)
into a Git-installable UPM **source** package, in the standard module layout. The editor
sources originally landed under PR #245 (2026-12-19) inside the runtime package
`com.hereticalsolutions.blockoutbrush.unity.coreclr`; this module-boundary restructuring
(owner-authorized 2026-12-21) splits them into their own module/package — the sibling
`modules/BlockoutBrush.Unity/` now carries the runtime half only:

```text
modules/BlockoutBrush.Unity.Editor/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.blockoutbrush.unity.editor/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Editor/                # editor asmdef + the 8 editor sources (retained GUIDs)
        │   └── SceneViewTools/    # the 3 scene-view tool sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

The package id follows the landed Persistence.Unity.Editor / WorldStreaming.Unity.Editor
standalone-editor convention (no `.coreclr` suffix on the package id; the assembly carries
the profile segment: `Heretical.BlockoutBrush.Unity.Editor.CoreCLR`).

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent blockout-brush core is NOT vendored and NOT a NuGet dependency of
this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then this adapter alongside its runtime sibling:

- `HereticalSolutions.BlockoutBrush.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush.IO` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush.IO.glTF` `0.1.0-alpha.1` (the GLB exporter)
- `HereticalSolutions.Math` `0.1.0-alpha.1` (compile-required by the editor assembly)

The UPM adapters `com.hereticalsolutions.blockoutbrush.unity.coreclr` (the runtime sibling —
the editor asmdef references its `Heretical.BlockoutBrush.Unity.CoreCLR` assembly; 7 of the
11 bodies consume runtime-adapter types) and `com.hereticalsolutions.math.unity.coreclr`
(the editor asmdef references `Heretical.Math.Unity.CoreCLR` directly) are declared co-install
dependencies. The runtime sibling co-installs `com.hereticalsolutions.meshgeneration.unity.coreclr`
(and, through it, `com.hereticalsolutions.splines.unity.coreclr`) and
`com.hereticalsolutions.math.unity.coreclr` transitively.

Assemblies: runtime `Heretical.BlockoutBrush.Unity.CoreCLR` (rootNamespace
`HereticalSolutions.BlockoutBrush.Unity`, in the sibling runtime package) + editor
`Heretical.BlockoutBrush.Unity.Editor.CoreCLR` (rootNamespace
`HereticalSolutions.BlockoutBrush.Unity.Editor`, Editor-platform-only).

Provenance, the split record, the reference-mapping census, and the compile-level evidence:
`migration.json` and `docs/migration/modules/blockoutbrush-unity-editor.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step (it is a UPM
source package, like the sibling BlockoutBrush.Unity and the landed Persistence.Unity.Editor /
WorldStreaming.Unity.Editor). Its local validation is packaging structure, GUID uniqueness,
provenance hashes (`eng/import-module.py --verify`), and the Option-C bridge consistency with
the landed adapters. Unity-side verification of the split (editor compile of the new two-package
layout, cross-package asmdef reference resolution, Git-URL consumer install) is a pending
owner action.