# com.hereticalsolutions.inputmanagement.unity.imgui

Unity 7 CoreCLR profile adapter for the Heretical Framework input-management stack — the
Dear ImGui debug UI layer of the Input Management Unity family: the screenspace-overlay
host and the runtime debug/remap window.

- Ported from `Assets/Scripts/Framework/Input managementV2.UI/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. The five `.cs` files land with the
  generation-suffix strip applied (runtime namespace `HereticalSolutions.InputManagement.Debug`,
  types `InputDebugOverlay` / `InputDebugWindow`, file names, `InputManagerV2` → `InputManager`,
  and the DTO namespace retargeted to `HereticalSolutions.InputManagement.DTOs`) plus
  consumer-facing string/doc cleanup (D-049); the retained `.meta` files keep their pinned
  Unity-generated GUIDs byte-identically. See
  `docs/migration/modules/inputmanagement-unity-imgui.md`.
- Runtime assembly: `Heretical.InputManagement.Unity.ImGui.CoreCLR` (runtime-only; the source
  folder carries no editor code and no asmdef at the pin).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then installs
this adapter, and the assembly definition's `precompiledReferences` resolve against the
project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.InputManagement.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `IInputDevice`, `DeviceCapabilities`, `DeviceMetadata`, `InputValue`, `EInputValueKind`,
  `ActionState`, `IRebindingOperation`, `EInputInteraction`, `EDeviceClass`,
  `EInputDeviceConnectionState`, the device capability interfaces (`ILEDDevice`,
  `IHapticDevice`, `IAdaptiveTriggerDevice`), and the input profile DTOs
  (`InputProfileDTO`, `InputActionDTO`, `ActivationSetDTO`, `RequirementDTO`).
- `HereticalSolutions.InputManagement` `0.1.0-alpha.1` (`net10.0`) — supplies `InputManager`
  and `InputProfilePresets`.
- `HereticalSolutions.DearImGui` `0.1.0-alpha.1` — supplies `ImGuiCustomController` (the
  overlay's controller field type); arrives through the co-install adapter's dependency
  closure with the `ImGui.NET` binding (exact pin `1.91.6.1`, native `cimgui`).

Declared co-install UPM dependencies (the asmdef references their assemblies):

- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui adapter
  (`AImGuiScreenspaceOverlayRenderer`, `IImGuiWindowDrawable`, `IImGuiDrawable`,
  `EImGuiRenderMode`).
- `com.hereticalsolutions.inputmanagement.unity.coreclr` `0.1.0-alpha.1` — the sibling Input
  Management adapter (`InputManagerHost`, the scene host whose `Manager` feeds the window).

Runtime `precompiledReferences`: `HereticalSolutions.InputManagement.Interfaces.dll`,
`HereticalSolutions.InputManagement.dll`, `HereticalSolutions.DearImGui.dll`,
`ImGuiNET.dll`. The bare `ImGuiNET.dll` name follows the landed DearImGui sibling's
spelling; the ImGui.NET package file is `ImGui.NET.dll` and the ReferencePath bridge matches
case/punctuation-insensitively. After the project-level restore, run the consuming project's
`eng/unity-nuget-reference-path.py` generator so the bridge emits the matching
`ReferencePath` entries; Unity's asmdef converter then resolves the bare references.

## Scope

The adapter ports the five `Input managementV2.UI` files:

- `InputDebugOverlay` — the screenspace-overlay host (derives
  `AImGuiScreenspaceOverlayRenderer`): resolves the scene `InputManagerHost` (or waits for
  it with a status message), constructs the `InputDebugWindow` over its `Manager`, and shows
  it fullscreen at runtime.
- `InputDebugWindow` (partial class, five files) — the Dear ImGui debug + remap window, a
  pure consumer of the manager read model and the live profile DTOs: an Actions tab (profile
  action table + live action state), a Devices tab (per-device capability readout, source
  handle/value tables with stick graphs, the vendor:product device-mode indicator, and
  rebinding capture with per-interaction source selection), a Contexts tab (binding-driven
  activation readout), a Bindings tab (the binding editor: action list, activation
  sets/requirements, live capture), a Playground tab (the `preset_debug_playground` profile
  created through `InputProfilePresets`), and an Outputs tab (LED color, haptic rumble, and
  adaptive-trigger effects over the device capability interfaces).

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin carries
no tests for this folder.

## License

MIT. See `LICENSE.md`.
