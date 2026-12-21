# com.hereticalsolutions.videoplayer.unity.imgui

Unity 7 CoreCLR profile adapter for the Dear ImGui integration of the Heretical Framework
VideoPlayer stack: the engine-agnostic `VideoPlayerContent` surface (landed in
`HereticalSolutions.VideoPlayer.ImGui`) hosted in Unity through DearImGui — the
`ImGuiVideoPlayerDrawable` window adapter, the `UnityGpuVideoTextureSource` GPU texture
binding, the shared `VideoPlayerHostWiring` graph, the screenspace-overlay and worldspace
GPU renderer hosts, and the SDL editor-window host with its `SdlVideoTextureSource`
software texture path.

- Ported from `Assets/Scripts/Framework/VideoPlayerV2.Unity.ImGui/` (5 `.cs`) and
  `Assets/Scripts/Framework/VideoPlayerV2.Unity.ImGui.Editor/` (2 `.cs`) at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 namespace normalization
  `HereticalSolutions.VideoPlayer.V2.Unity.ImGui[.Editor]` ->
  `HereticalSolutions.VideoPlayer.Unity.ImGui[.Editor]` and the matching `using`/menu-path
  retargets; bodies are otherwise logic-identical. The `.cs.meta` sidecars retain their
  pinned Unity-generated GUIDs.
- Runtime assembly: `Heretical.VideoPlayer.Unity.ImGui.CoreCLR`; editor assembly:
  `Heretical.VideoPlayer.Unity.ImGui.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/VideoPlayer.Unity.ImGui/src/com.hereticalsolutions.videoplayer.unity.imgui`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The legacy
  Mono/netstandard profile, when authored, ships separately under the unsuffixed id and
  must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.VideoPlayer` `0.1.0-alpha.1` — the engine-independent player, playlist,
  and factories (brings the transitive `LibVLCSharp` package)
- `HereticalSolutions.VideoPlayer.Interfaces` `0.1.0-alpha.1` — `IVideoPlayer`,
  `IVideoTextureSource`, `VideoSource`
- `HereticalSolutions.VideoPlayer.ImGui` `0.1.0-alpha.1` — the engine-agnostic
  `VideoPlayerContent` surface (brings the exact-pinned `ImGui.NET` package)
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the engine-independent Dear ImGui + SDL2
  core (`ImGuiSDLRenderingContext`); brings the exact-pinned third-party closure:
  `ImGui.NET` `1.91.6.1` (native `cimgui`), `Silk.NET.SDL` `2.23.0` (transitively
  `Silk.NET.Maths` `2.23.0`)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`
- `HereticalSolutions.Logging` `0.1.0-alpha.1` — the logging core the editor host's
  `LoggerFactoryUnity.BuildDefaultUnityLogger(Type)` overload resolution needs (the
  `LoggerBuilder` extension overloads live in this assembly) and the Logging.Unity adapter's
  own asmdef requires

and installs the UPM adapters (declared in this package's `dependencies`; UPM resolves version
dependencies only from a UPM registry or an embedded package, so the consumer supplies them by
Git URL or embeds them alongside this package):

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui Unity
  hosts (`AImGuiScreenspaceOverlayGPURenderer`, `AImGuiWorldspaceGPURenderer`,
  `AImGuiSDLEditorWindow`, `IImGuiWindowDrawable`, `EImGuiRenderMode`)
- `com.hereticalsolutions.videoplayer.unity.coreclr` `0.1.0-alpha.1` — the Unity texture
  adapter (`UnityVideoPlayerAdapter`, `UnityVideoPlayerFactory`, `VideoSourceAsset`)
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Unity debug logger
  factory (`LoggerFactoryUnity`) the editor host builds its logger with

The asmdefs reference the framework/third-party DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md`
section 9). `UnityEngine`/`UnityEditor` are provided by the editor and need no reference.
Native `cimgui`/SDL2 and libvlc resolution under the Unity editor/player is a pending owner
verification.

## Contents

- `Runtime/`: `ImGuiVideoPlayerDrawable` (the `VideoPlayerContent` -> `IImGuiWindowDrawable`
  adapter), `UnityGpuVideoTextureSource` (the adapter -> GPU renderer texture-registry
  binding), `VideoPlayerHostWiring` (the shared player/adapter/playlist/content graph), and
  the two GPU renderer hosts (`VideoPlayerOverlayRenderer`, `VideoPlayerWorldspaceRenderer`).
- `Editor/`: `VideoPlayerEditorWindow` (the SDL editor-window host under
  `Tools/Heretical Solutions/Video Player/Video Player Window`) and `SdlVideoTextureSource`
  (the software-renderer texture path over `IVideoTextureSource`).

## Tests

The source folders carry no tests; none are authored. The engine-independent content surface
is covered by the headless suite in `modules/VideoPlayer.ImGui`; the Unity host glue is
verified in the editor (pending owner action). If Unity tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.