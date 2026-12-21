# WebBrowser.Unity.ImGui — UPM adapter module (Unity 7 CoreCLR profile)

Port of the Web browser DearImGui UI (`Web browser/UI/` + `Web browser.Unity/UI/`) into a
Git-installable UPM **source** package, in the standard module layout:

```text
modules/WebBrowser.Unity.ImGui/
├── migration.json                 # provenance: source pin, hashes, authored files
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.webbrowser.unity.imgui/   # the actual UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        ├── Runtime.meta
        └── Runtime/               # asmdef + the ported UI content and render hosts
            ├── BrowserContent.cs                       # pinned GUID retained
            ├── WebBrowserOverlayGPURenderer.cs         # pinned GUID retained
            ├── WebBrowserWorldspaceGPURenderer.cs      # pinned GUID retained
            ├── WebBrowserWorldspaceRenderer.cs         # pinned GUID retained
            └── Heretical.WebBrowser.Unity.ImGui.CoreCLR.asmdef
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder — so module documentation and provenance never mix into the published package
payload.

## Distribution model (Option C: project-level NuGet first, then UPM adapter)

The engine-independent WebBrowser core is NOT vendored and NOT a NuGet-backed UPM
dependency — it landed as NuGet packages (batch 9) and the consuming project installs it
at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.WebBrowser.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.WebBrowser` `0.1.0-alpha.1`
- `HereticalSolutions.Blitz.Native` `0.1.0-alpha.1` (transitive via `.Interfaces`; the
  adapter references its DLL because `BrowserContent` consumes `BlitzHyperlink` members —
  no P/Invoke, no native payload here)
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` (brings the `ImGui.NET` `1.91.6.1`
  closure)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

This package declares two co-install UPM dependencies —
`com.hereticalsolutions.dearimgui.unity.coreclr` (the Dear ImGui adapter; the three
render hosts derive from its `AImGui*` base classes) and
`com.hereticalsolutions.logging.unity.coreclr` (runtime `LoggerFactoryUnity` logger
construction in those base classes) — per the landed MemoryProfiling.Unity precedent. The
asmdef `precompiledReferences` (bare `.dll` names) resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`;
`docs/migration/upm-distribution.md` §9). No NuGetForUnity TFM trimming, no runtime
downloads, no vendored DLLs (owner rule 2026-12-12, D-105).

## Provenance

- Source: `Assets/Scripts/Framework/Web browser/UI/BrowserContent.cs` and
  `Assets/Scripts/Framework/Web browser.Unity/UI/` (three render hosts) at pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (read-only). `BrowserContent.cs` lands
  byte-identical (its `(object, object)` `PageLoaded` handler compiles as-is via parameter
  contravariance); the three render hosts land with one disclosed transform recorded in
  `migration.json` (a dead-using strip); the four `.cs.meta` files retain their pinned
  Unity-generated GUIDs byte-identically. Authored
  files use deterministic path-based GUIDs from the projection tool's scheme
  (`eng/pack-unity-dependencies.py`); all GUIDs were verified unique across the product.
  See `docs/migration/modules/webbrowser-unity-imgui.md`.
- The source folders carried no asmdef (the family compiled into the parent
  `Framework.asmdef` umbrella); the CoreCLR asmdef is authored fresh (D-095 convention).
- `Web browser/Unity/WebBrowserTest.cs` is **excluded** — the superseded-`StanleyVM` demo
  harness (its only StanleyVM touch is an unused `using`; the file also drives
  `BlitzRenderer`/`LoggerFactoryUnity` directly and its "does NOT call native code" doc
  comment is factually wrong). A future landing needs the owner's Stanley→DiligentScript
  retarget ruling recorded in the core dossier.
- The engine-independent core (`Web browser/` + `Web browser.Interfaces/` implementation
  files) landed as `modules/WebBrowser` + `modules/WebBrowser.Interfaces` (batch 9) and is
  consumed here as project-level NuGet packages; its process documents and
  `module.dependencies.json` were excluded by that landing.

## Build/test boundary

This module has **no** dotnet project, NuGet package, or CI verification step in this
landing (it is a UPM source package, like the landed adapters). Its local validation is
packaging structure, GUID uniqueness, provenance hashes
(`eng/import-module.py --verify`), and the Option-C bridge consistency with the landed
adapters. Unity-side verification (compile, browser-UI smoke test with a real page load,
consumer install) is a pending owner action. Do not install a legacy Mono `.unity` profile
alongside this CoreCLR profile — they expose duplicate public types (none is authored in
this phase).