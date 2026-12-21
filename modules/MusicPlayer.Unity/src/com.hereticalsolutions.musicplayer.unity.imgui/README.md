# com.hereticalsolutions.musicplayer.unity.imgui

Unity 7 CoreCLR profile adapter for the Heretical Framework music-player UI — the Dear
ImGui integration layer of the `Music player.Unity` source family: the Winamp-style
player window content over the engine-independent `IAudioPlayer` contract, four runtime
renderer hosts, and three editor hosts.

- Ported from `Assets/Scripts/Framework/Music player.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. The five Runtime `.cs` files land
  byte-identical (pinned GUIDs retained); the three Editor `.cs` files land transformed
  (menu-path strips, a dead `RepositoryFactory` seam removal, one stale-doc repair — all
  recorded in `migration.json`); the retained `.meta` files keep their pinned
  Unity-generated GUIDs. See
  `docs/migration/modules/musicplayer-unity-imgui.md`.
- Runtime assembly: `Heretical.MusicPlayer.Unity.ImGui.CoreCLR`; editor assembly:
  `Heretical.MusicPlayer.Unity.ImGui.Editor.CoreCLR`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definitions' `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.MusicPlayer` `0.1.0-alpha.1` (`net10.0`) — supplies `IAudioPlayer`,
  `AudioPlayerOpenALSoft`, `AudioFormatInfo`, `EAudioEngines`, `IFFTAnalyzer`,
  `FFTAnalyzer`. Its own closure (`MathNet.Numerics`, `NVorbis`, `NLayer`,
  `Silk.NET.OpenAL`, `HereticalSolutions.Logging.Interfaces`) arrives with it.
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `ILogger`, `ESeverity`, `ILogStatement`.
- `HereticalSolutions.Logging` `0.1.0-alpha.1` (`net10.0`) — supplies `LoggerFactory`
  and `LoggerBuilder` (editor hosts only).
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` (`net10.0`) — supplies
  `ImGuiCustomController`; `ImGui.NET` `1.91.6.1` (native `cimgui`) arrives through its
  dependency closure, which the co-install DearImGui adapter brings in.

Declared co-install UPM dependencies (the asmdefs reference their assemblies):

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter (`AImGuiScreenspaceOverlayRenderer`, `AImGuiScreenspaceOverlayGPURenderer`,
  `AImGuiWorldspaceRenderer`, `AImGuiWorldspaceGPURenderer`,
  `AImGuiSDLEditorWindow`, `IImGuiWindowDrawable`, `EImGuiRenderMode`).
- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Logging Unity
  adapter (`LoggerFactoryUnity.BuildDefaultUnityLogger`, the Unity debug-log sink the
  DearImGui base-class logger and the editor hosts build through).

Runtime `precompiledReferences`: `HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `HereticalSolutions.MusicPlayer.dll`,
`ImGuiNET.dll`. Editor `precompiledReferences`: the four above plus
`HereticalSolutions.Logging.dll`. The bare `ImGuiNET.dll` name follows the landed
DearImGui sibling's spelling; the ImGui.NET package file is `ImGui.NET.dll` and the
ReferencePath bridge matches case/punctuation-insensitively. After the project-level
restore, run the consuming project's `eng/unity-nuget-reference-path.py` generator so
the bridge emits the matching `ReferencePath` entries; Unity's asmdef converter then
resolves the bare references.

**Host OpenAL note:** `AudioPlayerOpenALSoft` binds `Silk.NET.OpenAL` and requires a
host-provided OpenAL native (e.g. system OpenAL Soft). No native OpenAL binary ships in
this package or its dependency closure; when no device is available the player reports
not-initialized and every method degrades safely rather than faking success.

## Scope

The adapter ports the eight `Music player.Unity` files:

- `WinampStyleMusicPlayerContent` — the Winamp-style ImGui window drawable (POCO):
  64-band smoothed FFT spectrum, full-track waveform overview with click-to-seek,
  play/pause/stop/previous/next controls, seekable progress slider, volume slider,
  double-click playlist, and a visual-only 10-band equalizer. Implements
  `IImGuiWindowDrawable`; hosts: the four runtime renderers and the editor window.
- Four runtime renderer hosts deriving from the landed DearImGui adapter's abstract
  renderers: `MusicPlayerOverlayRenderer` (SDL overlay), `MusicPlayerOverlayGPURenderer`
  (GPU overlay), `MusicPlayerWorldspaceRenderer` (SDL worldspace),
  `MusicPlayerWorldspaceGPURenderer` (GPU worldspace). Each constructs an
  `AudioPlayerOpenALSoft`, feeds it to the content, and disposes it on destroy.
- `MusicPlayerEditorWindow` — Dear ImGui SDL editor window host
  (`Tools/Heretical Solutions/Music Player/Music Player Window`): derives from
  `AImGuiSDLEditorWindow`, builds the default Unity logger, repaints while playing.
- `MusicPlayerWindow` — plain-IMGUI `EditorWindow` host
  (`Tools/Heretical Solutions/Music Player/Music Player`): segmented Winamp-style
  spectrum bars, peak-hold markers, seek/volume sliders, file loading via the editor
  file panel.
- `MusicPlayerMenuItems` — scene-creation menu items
  (`Tools/Heretical Solutions/Music Player/Create {Worldspace,Overlay} Player
  ({SDL,GPU})`) that add the matching renderer component to a new GameObject.

File loading in the runtime content is editor-only (`#if UNITY_EDITOR`
`EditorUtility.OpenFilePanelWithFilters`); on built players the content reports that
file loading is editor-only.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests for this folder.

## License

MIT. See `LICENSE.md`.