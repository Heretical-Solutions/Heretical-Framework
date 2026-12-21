# com.hereticalsolutions.dearimgui.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework Dear ImGui stack.

- Ported from `Assets/Scripts/Framework/DearImGui.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (33 of the 34 sources byte-identical; one
  documented editor-menu transform removes the two menu items that opened source-monolith
  internal docs at `Assets/...` paths that cannot exist in a UPM package).
- Runtime assembly: `Heretical.DearImGui.Unity.CoreCLR`; editor assembly:
  `Heretical.DearImGui.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/DearImGui.Unity/src/com.hereticalsolutions.dearimgui.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.dearimgui.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — the engine-independent Dear ImGui + SDL2 core
  (`ImGuiCustomController`, `ImGuiSDLRenderer`, `ImGuiSDLRenderingContext`); it brings the
  exact-pinned third-party closure: `ImGui.NET` `1.91.6.1` (native `cimgui`), `Silk.NET.SDL`
  `2.23.0` (transitively `Silk.NET.Core`/`Silk.NET.Maths` `2.23.0` and `Ultz.Native.SDL`
  `2.32.10` native SDL2 binaries)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger` / `ESeverity`

and installs the UPM runtime adapter

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Unity debug logger
  factory (`LoggerFactoryUnity`) the hosts build their loggers with. This package declares
  it in its `dependencies`; UPM resolves version dependencies only from a UPM registry or an
  embedded package, so the consumer supplies it by Git URL or embeds it alongside this package.

The asmdefs reference the framework/third-party DLLs by bare name through
`precompiledReferences` (`HereticalSolutions.DearImGui.dll`,
`HereticalSolutions.Logging.Interfaces.dll`, `ImGuiNET.dll`, `Silk.NET.SDL.dll`); they resolve
against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine`/`UnityEditor` are provided by the editor and need no reference. Native `cimgui`/SDL2
resolution under the Unity editor/player is a pending owner verification.

## Contents

- `Runtime/`: the three SDL software-renderer hosts (`AImGuiScreenspaceCameraRenderer`,
  `AImGuiScreenspaceOverlayRenderer`, `AImGuiWorldspaceRenderer`), the GPU `CommandBuffer`
  renderer (`ImGuiCommandBufferRenderer`) and its three GPU hosts, the Unity event input pump
  (`ImGuiUnityInput`), the runtime input processor (`ImGuiRuntimeInput`), the fullscreen helper
  (`ImGuiFullscreenHelper`), the scene-setup utility (`ImGuiRendererSetup`), the content
  contracts (`IImGuiDrawable`, `IImGuiWindowDrawable`, `EImGuiRenderMode`), the six example
  renderer/content pairs under `Examples/`, and the two hidden shaders under `Resources/`
  (`Hidden/ImGui`, `Hidden/ImGuiGPU` — the GPU renderer's `Resources.Load` fallback path).
- `Editor/`: the SDL editor-window base (`AImGuiSDLEditorWindow`), the runtime-renderer menu
  items (`ImGuiRuntimeMenuItems`), the Hello World and SDL demo windows under `Samples/`, and
  the two empty placeholder content files from the source snapshot.

## Tests

The source folder carries no tests; none are authored. The engine-independent core package
carries the headless ImGui/SDL suite for the shared host logic. If Unity tests are added later,
they compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.