# VideoPlayerV2.Unity.ImGui — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Unity-facing Dear ImGui VideoPlayer integration (`VideoPlayerV2.Unity.ImGui` +
`VideoPlayerV2.Unity.ImGui.Editor` — one cohesive adapter family split into one UPM package
with a Runtime and an Editor assembly) into a Git-installable UPM **source** package, in the
standard module layout:

```text
modules/VideoPlayer.Unity.ImGui/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.videoplayer.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime/               # asmdef + the 5 ported runtime sources (retained GUIDs)
        ├── Editor/                # asmdef + the 2 ported editor sources (retained GUIDs)
        └── (folder .meta files)
```

The UPM package root is the nested folder containing `package.json` — NOT the module folder —
so module documentation and provenance never mix into the published package payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent VideoPlayer ImGui content is NOT vendored and NOT a NuGet dependency
of this package. The consuming project installs the NuGet packages at the project level first
(native MSBuild NuGet), then this adapter:

- `HereticalSolutions.VideoPlayer` `0.1.0-alpha.1` (brings the transitive `LibVLCSharp`)
- `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.VideoPlayer.ImGui` `0.1.0-alpha.1` (the `VideoPlayerContent` surface;
  brings the exact-pinned `ImGui.NET`)
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` (brings the `ImGui.NET`/`Silk.NET.SDL`/
  `Silk.NET.Maths` closure)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Logging` `0.1.0-alpha.1` (the editor host's
  `LoggerFactoryUnity.BuildDefaultUnityLogger(Type)` overload resolution needs the
  `LoggerBuilder` extension overloads; the Logging.Unity adapter's asmdef requires it too)

The three UPM-to-UPM co-install dependencies — `com.hereticalsolutions.dearimgui.unity.coreclr`,
`com.hereticalsolutions.videoplayer.unity.coreclr`, and `com.hereticalsolutions.logging.unity.coreclr`
(all `0.1.0-alpha.1`) — are declared in `package.json` per the landed cross-UPM co-install
pattern (MusicPlayer.Unity/VideoPlayer.Unity/DearImGui.Unity); the consumer supplies them by
Git URL or embed (UPM resolves version dependencies only from a registry or an embedded
package). The dependency graph is acyclic: Logging.Unity declares none, DearImGui.Unity and
VideoPlayer.Unity declare Logging.Unity, and this package declares all three.

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime downloads,
no vendored DLLs (owner rule 2026-12-12, D-105). LibVLC native binaries are not carried by
this package or its closure — the VideoPlayer.Unity factory probes plugin folders; shipping
libvlc natives is a separate backend decision.

## Provenance

- Source: `Assets/Scripts/Framework/VideoPlayerV2.Unity.ImGui/` (5 `.cs`) and
  `Assets/Scripts/Framework/VideoPlayerV2.Unity.ImGui.Editor/` (2 `.cs`) at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). The `.cs` files land with the D-015
  namespace normalization `HereticalSolutions.VideoPlayer.V2.Unity.ImGui[.Editor]` →
  `HereticalSolutions.VideoPlayer.Unity.ImGui[.Editor]`, the matching `using` retargets, the
  editor menu-path strip (`Tools/Heretical Solutions/V2/Video Player/...` →
  `Tools/Heretical Solutions/Video Player/...`), the two D-049 renderer-summary rewrites, and
  one unused-`using` removal in `VideoPlayerHostWiring.cs` (the runtime asmdef does not
  reference the Logging.Unity assembly; see the dossier); bodies are otherwise logic-identical.
  The `.cs.meta` sidecars retain their pinned Unity-generated GUIDs; authored files use
  deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
- The source `VideoPlayerV2.Unity.ImGui.asmdef` and
  `VideoPlayerV2.Unity.ImGui.Editor.asmdef` are excluded and the two CoreCLR asmdefs are
  authored fresh per the D-095 convention (their references name the source-project assemblies
  `Heretical.VideoPlayerV2.Interfaces`, `Heretical.VideoPlayerV2`, the discarded `Core`
  umbrella, and the source `.ImGui` assembly). Recorded in `migration.json`.
- Excluded: the Framework-level `VideoPlayerV2.Unity.ImGui.meta` and
  `VideoPlayerV2.Unity.ImGui.Editor.meta` sidecars (a UPM package root is not an Assets
  folder) and the sibling `VideoPlayerV2.Editor` / `VideoPlayerV2.Tests` folders (separate
  candidates; the engine-independent ImGui tests belong to the landed VideoPlayer.ImGui).
  See `docs/migration/modules/videoplayer-unity-imgui.md`.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this landing
(it is a UPM source package, like VideoPlayer.Unity/DearImGui.Unity/MusicPlayer.Unity). Its
local validation is packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile in a Unity 7000.0 CoreCLR editor, both asmdefs'
static census confirmed by the owner's compile, editor-window/overlay/worldspace smoke runs,
Git-URL consumer install with the NuGet packages + ReferencePath bridge resolve, the three
UPM co-installs, libvlc native provisioning) is a pending owner action. Do not install a
legacy Mono `.unity` profile alongside this CoreCLR profile — they expose duplicate public
types (none is authored in this phase).