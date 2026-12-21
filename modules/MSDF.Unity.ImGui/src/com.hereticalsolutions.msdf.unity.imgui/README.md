# com.hereticalsolutions.msdf.unity.imgui

Unity 7 CoreCLR profile adapter for the Heretical Framework MSDF text stack — the
Dear ImGui integration layer of the MSDF Unity adapter family: the engine-free atlas
inspector content (a POCO over `IReadOnlyMSDFFont`) and its editor window host.

- Ported from `Assets/Scripts/Framework/MSDFV2.Unity.ImGui/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. The two `.cs` files land with the
  generation-suffix strip applied (runtime namespace `HereticalSolutions.MSDF.Unity.ImGui`,
  editor namespace `HereticalSolutions.MSDF.Unity.ImGui.Editor`), the editor menu path
  stripped of its generation segment, and two source-project type/search references
  retargeted to the landed package namespaces; the retained `.meta` files keep their
  pinned Unity-generated GUIDs. See `docs/migration/modules/msdfv2-unity-imgui.md`.
- Runtime assembly: `Heretical.MSDF.Unity.ImGui.CoreCLR`; editor assembly:
  `Heretical.MSDF.Unity.ImGui.Editor.CoreCLR`.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** NuGet-backed UPM dependencies and vendors **no** DLLs. The
consuming project provides the framework packages at the project level first, then
installs this adapter, and the assembly definitions' `precompiledReferences` resolve
against the project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.MSDF.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies
  `IReadOnlyMSDFFont`, `GlyphEntry`, `GlyphRect`, `TextLayoutSettings`,
  `TextLayoutResult`, `PositionedGlyph`, `ITextGlyphSink`.
- `HereticalSolutions.MSDF` `0.1.0-alpha.1` (`net10.0`) — supplies `TextLayouter`.
- `ImGui.NET` — the Dear ImGui binding; arrives through the
  `HereticalSolutions.DearImGui` `0.1.0-alpha.1` dependency closure (exact pin
  `1.91.6.1`, native `cimgui`), which the co-install adapter below brings in.

Declared co-install UPM dependencies (the asmdefs reference their assemblies):

- `com.hereticalsolutions.msdf.unity.coreclr` `0.1.0-alpha.1` — the sibling MSDF
  adapter (`MSDFFontAsset`, the editor window's font source).
- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` — the Dear ImGui
  adapter (`IImGuiDrawable`, `AImGuiSDLEditorWindow`).

Runtime `precompiledReferences`: `HereticalSolutions.MSDF.Interfaces.dll`,
`HereticalSolutions.MSDF.dll`, `ImGuiNET.dll`. Editor `precompiledReferences`:
`HereticalSolutions.MSDF.Interfaces.dll`. The bare `ImGuiNET.dll` name follows the
landed DearImGui sibling's spelling; the ImGui.NET package file is `ImGui.NET.dll` and
the ReferencePath bridge matches case/punctuation-insensitively. After the
project-level restore, run the consuming project's `eng/unity-nuget-reference-path.py`
generator so the bridge emits the matching `ReferencePath` entries; Unity's asmdef
converter then resolves the bare references.

## Scope

The adapter ports the two `MSDFV2.Unity.ImGui` files:

- `MSDFAtlasInspectorContent` — engine-free Dear ImGui content (POCO, no UnityEngine
  types): atlas info, a filterable glyph grid (codepoint range + label filter),
  per-glyph metrics/UV readout, and a live layout preview that runs the real
  `TextLayouter` and reports the result metrics. Implements `IImGuiDrawable`; hosts:
  the editor window and (by construction) any runtime ImGui host.
- `MSDFAtlasInspectorWindow` — editor window host
  (`Tools/Heretical Solutions/MSDF/Atlas Inspector`): derives from
  `AImGuiSDLEditorWindow`, resolves the selected `MSDFFontAsset` (or the first one in
  the project) and feeds it to the content.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run. The source pin
carries no tests for this folder.

## License

MIT. See `LICENSE.md`.
