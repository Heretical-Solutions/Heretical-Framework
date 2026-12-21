# BlockoutBrush.Unity — UPM adapter module (Unity 7 CoreCLR profile, runtime-only)

Port of the Unity-facing blockout-brush runtime integration (`BlockoutBrush.Unity`) into a
Git-installable UPM **source** package, in the standard module layout. The editor half
(`BlockoutBrush.Unity.Editor`, originally landed under PR #245 inside this package) was split
into the sibling module `modules/BlockoutBrush.Unity.Editor/` on 2026-12-21
(owner-authorized module-boundary restructuring; see
`docs/migration/modules/blockoutbrush-unity-editor.md`):

```text
modules/BlockoutBrush.Unity/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.blockoutbrush.unity.coreclr/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 5 runtime sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent blockout-brush core is NOT vendored and NOT a NuGet dependency of
this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.BlockoutBrush.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush.IO` `0.1.0-alpha.1`
- `HereticalSolutions.MeshGeneration.Interfaces` `0.1.0-alpha.1`

(`HereticalSolutions.BlockoutBrush.IO.glTF` and the compile-required `HereticalSolutions.Math`
reference are editor-side and moved to the sibling editor package on 2026-12-21; the runtime
bodies reach no `HereticalSolutions.Math` type directly.) The UPM adapter
`com.hereticalsolutions.meshgeneration.unity.coreclr` is declared a co-install (it also
co-installs `com.hereticalsolutions.splines.unity.coreclr` and
`com.hereticalsolutions.math.unity.coreclr` transitively); the `math.unity` co-install was
editor-only and moved to the sibling editor package on 2026-12-21.

Assembly: runtime `Heretical.BlockoutBrush.Unity.CoreCLR`
(rootNamespace `HereticalSolutions.BlockoutBrush.Unity`). The editor assembly
`Heretical.BlockoutBrush.Unity.Editor.CoreCLR` (rootNamespace
`HereticalSolutions.BlockoutBrush.Unity.Editor`, Editor-platform-only) lives in the sibling
package `com.hereticalsolutions.blockoutbrush.unity.editor`
(`modules/BlockoutBrush.Unity.Editor/`).

Provenance, the reference-mapping census, the D-049 doc-rewrite records, and the
compile-level evidence: `migration.json` and
`docs/migration/modules/blockoutbrush-unity.md`; the editor-split record:
`docs/migration/modules/blockoutbrush-unity-editor.md`.