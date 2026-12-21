# com.hereticalsolutions.screenrecording.ui.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework screen recording stack —
the Dear ImGui recording-overlay UI module of the ScreenRecording family (the source
`ScreenRecordingV2.UI` folder at source pin `e095e8099479b0028f83e968934f43380af4cd0d`,
landed under the canonical family name `ScreenRecording.UI` per
`docs/migration/family-inventory.md` §B.4).

- Ported from `Assets/Scripts/Framework/ScreenRecordingV2.UI/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (2 `.cs` files). The two `.cs` files carry
  the D-015 generation strip (`namespace HereticalSolutions.ScreenRecording.V2.UI` →
  `HereticalSolutions.ScreenRecording.UI`) plus one D-049 doc-line rewrite (the shipped
  `///` summary dropped its generation token); everything else is byte-identical to the
  pin, and their `.cs.meta` files retain the pinned Unity-generated GUIDs byte-identically.
  See `docs/migration/modules/screenrecording-ui.md`.
- Runtime assembly: `Heretical.ScreenRecording.UI.CoreCLR` (canonical family + the CoreCLR
  profile segment per the D-095/D-110 convention; rootNamespace
  `HereticalSolutions.ScreenRecording.UI`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definition's `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.ScreenRecording.Interfaces` `0.1.0-alpha.1` (`net10.0`) —
  `RecordingState`, `VideoCodec`, `RecordingResult`, `IRecordingStats`, `IScreenRecorder`:
  the contracts the overlay reads and drives.
- `ImGui.NET` — the Dear ImGui binding; arrives through the `HereticalSolutions.DearImGui`
  `0.1.0-alpha.1` dependency closure (exact pin `1.91.6.1`), which the co-install adapter
  below brings in.
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` (`net10.0`) — `ILogger`, the
  overlay's optional logger (genuinely consumed by the UI body).

Declared co-install UPM dependencies (the asmdef references their assemblies):

- `com.hereticalsolutions.screenrecording.unity.coreclr` `0.1.0-alpha.1` — the
  ScreenRecording Unity adapter (`ScreenRecorderBehaviour`, the composition-root
  MonoBehaviour the overlay drives).
- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter (`IImGuiWindowDrawable`, `EImGuiRenderMode`, `AImGuiWorldspaceGPURenderer`,
  the render hosts).

Runtime `precompiledReferences`: `HereticalSolutions.ScreenRecording.Interfaces.dll`,
`ImGuiNET.dll`, `HereticalSolutions.Logging.Interfaces.dll`. The bare `ImGuiNET.dll`
name follows the landed DearImGui sibling's spelling (the ImGui.NET package file is
`ImGui.NET.dll`; the ReferencePath bridge matches case/punctuation-insensitively).
The concrete core `HereticalSolutions.ScreenRecording.dll` is deliberately **not**
referenced: a body-level census proves the UI consumes no core-implementation type (it
binds the behaviour and the Interfaces contracts only — the D-005 minimal closure,
mirroring the Particles.UI satellite). The core remains a project-level requirement of
the behaviour adapter, which this satellite references. After the project-level restore,
run the consuming project's `eng/unity-nuget-reference-path.py` generator so the bridge
emits the matching `ReferencePath` entries.

## Scope

The adapter ports the two `ScreenRecordingV2.UI` source files:

- `ScreenRecorderContent` — the Dear ImGui recording overlay (POCO over
  `ScreenRecorderBehaviour`, hosted via any `IImGuiWindowDrawable` host): a recording
  state header with status color and recorded duration, transport buttons (Start /
  Stop / Pause / Resume), an optional output-path text field with the default
  `recording.mkv`, the record-audio toggle, frame-rate and resolution settings
  (full / 1920x1080 / 1280x720 / 640x360) with a custom-width/height pair, the codec
  picker (AV1 / H.264 / VP9), a live telemetry block (state, captured/encoded/dropped/
  duplicated/queued frames, encoded bytes, audio buffers), and the last completed
  recording result (success, path, file size, duration, error message).
- `ScreenRecorderWorldspaceRenderer` — the worldspace GPU renderer component that hosts
  the overlay: ensures a `ScreenRecorderBehaviour` exists on the scene (finding one or
  creating one on Awake) and wires the overlay content to it, disposing the content on
  destroy.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests for this family.

## License

MIT. See `LICENSE.md`.