# com.hereticalsolutions.webbrowser.unity.imgui

Unity 7 CoreCLR profile adapter for the Heretical Framework Web browser stack — the
Dear ImGui integration layer of the landed engine-independent `HereticalSolutions.WebBrowser`
core: the browser UI content plus its three Unity render hosts.

- Ported from `Assets/Scripts/Framework/Web browser/UI/` and
  `Assets/Scripts/Framework/Web browser.Unity/UI/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. `BrowserContent.cs` lands byte-identical to
  the pin — its `(object, object)` `PageLoaded` handler converts to
  `EventHandler<DocumentLoadedEventArgs>` via parameter contravariance and compiles as-is;
  the three render hosts land with one disclosed transform recorded in `migration.json` (a
  dead-using strip); the four `.cs.meta` files retain their pinned Unity-generated GUIDs
  byte-identically. See `docs/migration/modules/webbrowser-unity-imgui.md`.
- Runtime assembly: `Heretical.WebBrowser.Unity.ImGui.CoreCLR`
  (rootNamespace `HereticalSolutions.WebBrowser.UI`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definition's `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.WebBrowser.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `IWebBrowser`, `IHTMLRenderer`, `Bookmark`, `PixelFormat`, and the event arguments
  (`NavigationStartedEventArgs`, `DocumentLoadedEventArgs`, `ErrorOccurredEventArgs`,
  `RenderCompletedEventArgs`).
- `HereticalSolutions.WebBrowser` `0.1.0-alpha.1` (`net10.0`) — supplies `WebBrowser`,
  `WebBrowserFactory`, and `BlitzRenderer`.
- `HereticalSolutions.Blitz.Native` `0.1.0-alpha.1` — arrives transitively through the
  `HereticalSolutions.WebBrowser.Interfaces` dependency (the contracts' hyperlink and
  user-agent signatures use `BlitzNativeExtended.BlitzHyperlink`/`BlitzUserAgent`); the
  adapter's asmdef references its `HereticalSolutions.Blitz.Native.dll` because
  `BrowserContent` consumes `BlitzHyperlink.GetHref()`/`GetTitle()` on the result of
  `IWebBrowser.FindHyperlinkAtPoint`. No P/Invoke surface and no native payload live in
  this package — the platform Blitz native stays the tracked-binary dependency of the
  landed `HereticalSolutions.Blitz.Native` module and is deployed by the consumer.
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — supplies `ImGuiCustomController`
  (`imguiController.IO`); brings the exact-pinned `ImGui.NET` `1.91.6.1` closure
  (native `cimgui` built from Dear ImGui 1.91.6).
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — supplies `ILogger`,
  `ESeverity`, and the `Prepare`/`ILogStatement` logging surface.

Declared co-install UPM dependencies:

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter; the asmdef references its `Heretical.DearImGui.Unity.CoreCLR` assembly for
  `AImGuiScreenspaceOverlayGPURenderer`, `AImGuiWorldspaceGPURenderer`,
  `AImGuiWorldspaceRenderer`, `IImGuiWindowDrawable`, and `EImGuiRenderMode`.
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Logging.Unity
  adapter; the inherited DearImGui.Unity base classes build their debug logger through
  `LoggerFactoryUnity` at runtime (transitive via DearImGui.Unity; declared directly here
  so the co-install is explicit, per the landed MemoryProfiling.Unity / DearImGui.Unity
  co-install precedent). No landed body of this module uses the Logging.Unity assembly at
  compile time, so the asmdef does not reference it.

Runtime `precompiledReferences`: `HereticalSolutions.WebBrowser.Interfaces.dll`,
`HereticalSolutions.WebBrowser.dll`, `HereticalSolutions.Blitz.Native.dll`,
`HereticalSolutions.DearImGui.dll`, `HereticalSolutions.Logging.Interfaces.dll`,
`ImGuiNET.dll`. The bare `ImGuiNET.dll` name follows the landed DearImGui sibling's
spelling; the ImGui.NET package file is `ImGui.NET.dll` and the ReferencePath bridge
matches case/punctuation-insensitively. After the project-level restore, run the
consuming project's `eng/unity-nuget-reference-path.py` generator so the bridge emits the
matching `ReferencePath` entries; Unity's asmdef converter then resolves the bare
references.

## Scope

The adapter ports the four Unity-track Web browser UI files:

- `BrowserContent` — the DearImGui browser UI content (`IImGuiWindowDrawable`):
  navigation controls (back/forward/reload/bookmark), the address bar with Enter-to-go,
  the aspect-fit rendered-page texture with mouse-wheel and scrollbar interaction,
  hyperlink hover tooltips and click navigation (with relative-URL resolution against the
  current page), and the status bar.
- `WebBrowserOverlayGPURenderer` — screenspace-overlay GPU host
  (`AImGuiScreenspaceOverlayGPURenderer`): interval-driven `browser.Render()` uploads to
  a `Texture2D` bound to the ImGui content.
- `WebBrowserWorldspaceGPURenderer` — worldspace GPU host
  (`AImGuiWorldspaceGPURenderer`): the same texture pipeline registered with the GPU
  renderer, re-rendering on `PageLoaded` and content `RenderRequested` events.
- `WebBrowserWorldspaceRenderer` — worldspace SDL host (`AImGuiWorldspaceRenderer`):
  the software-renderer variant of the worldspace host with the same interval pipeline.

The engine-independent core (`WebBrowser`, `WebBrowser.Interfaces`, `Blitz.Native`) is
NOT re-ported here — it landed as NuGet packages (batch 9) and is consumed at project
level per the recipe above.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin carries
no tests for these folders (the source's `Web browser/Unity/WebBrowserTest.cs` is a
superseded-StanleyVM demo harness, excluded — see the dossier).

## License

MIT. See `LICENSE.md`.