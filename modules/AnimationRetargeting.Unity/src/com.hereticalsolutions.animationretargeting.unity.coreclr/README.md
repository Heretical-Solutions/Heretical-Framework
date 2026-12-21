# com.hereticalsolutions.animationretargeting.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework animation retargeting workbench.

- Ported from `Assets/Scripts/Framework/Animation retargeting.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  consumer-facing doc rewrites recorded in the module's `migration.json`; the two empty
  Stage-1 scaffold markers are dropped — no public API; the source asmdefs are replaced
  by the authored CoreCLR asmdefs).
- Runtime assembly: `Heretical.AnimationRetargeting.Unity.CoreCLR`; editor assembly:
  `Heretical.AnimationRetargeting.Unity.Editor.CoreCLR`; EditMode test assembly:
  `Heretical.AnimationRetargeting.Unity.CoreCLR.Tests`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/AnimationRetargeting.Unity/src/com.hereticalsolutions.animationretargeting.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.animationretargeting.unity` and must not be installed together with this one.

## Dependencies (Option C)

A UPM package cannot resolve its own dependencies. The consuming project installs the
framework NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.AnimationRetargeting.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.AnimationRetargeting` `0.1.0-alpha.1`
- `HereticalSolutions.AnimationRetargeting.ImGui` `0.1.0-alpha.1`
- `HereticalSolutions.Animation.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Animation` `0.1.0-alpha.1`
- `HereticalSolutions.IK.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.IK` `0.1.0-alpha.1`
- `HereticalSolutions.IK.DI` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`

(`HereticalSolutions.DI.Interfaces` flows in transitively through `HereticalSolutions.IK.DI`'s
NuGet closure; no direct binding to it is declared — control-compile-verified.)

and three UPM co-install dependencies:

- `com.hereticalsolutions.animation.unity.coreclr` `0.1.0-alpha.1` (the `UnityClipSink`
  runtime bridge + the `AnimationClipAssetWriter` / `AnimationModeSampler` /
  `PlayableGraphSampler` / `RotationExportMode` editor bridges)
- `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` (the Unity <-> System.Numerics
  conversions used by the components and the curve handles)
- `com.hereticalsolutions.dearimgui.unity.coreclr` `0.1.0-alpha.1` (the
  `AImGuiSDLEditorWindow` host + the `IImGuiWindowDrawable` contract; its own
  `com.hereticalsolutions.logging.unity.coreclr` co-install flows transitively)

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine`/`UnityEditor` are provided by the editor and need no reference. The editor and
test asmdefs also carry `Heretical.Math.Unity.CoreCLR` + `Unity.Mathematics` references per the
D-111 extension-group rule: the shared-namespace `UnityConversions` + `MathematicsConversions`
group's binding closure spans `HereticalSolutions.Math.dll` (enforced — control-compile CS0012)
and the Unity.Mathematics types. The editor asmdef references BOTH landed DearImGui assemblies
(`Heretical.DearImGui.Unity.CoreCLR` for `IImGuiWindowDrawable`/`EImGuiRenderMode`,
`Heretical.DearImGui.Unity.Editor.CoreCLR` for `AImGuiSDLEditorWindow`) per the D-111
reference-completeness rule. No vendored DLLs (owner rule 2026-12-12, D-105).

## Contents

- `Runtime/`: `LocatorComponent` (the scene locator host — bone/transform resolution with
  static/dynamic drive modes), `RetargetSkeletonComponent` (the skeleton mirror — rest-pose
  capture, world evaluation, pose application), `RetargetTrackComponent` (the source-clip host
  with the AnimationMode-sampler flag), `PoseApplier` (the clip-data-to-hierarchy applier over
  `UnityClipSink`).
- `Editor/`: `AnimationRetargetingWindow` (the `AImGuiSDLEditorWindow` host),
  `WorkbenchDrawableAdapter` (the `IImGuiWindowDrawable` adapter over the engine-free
  `WorkbenchDraw`), `WorkbenchCommands` (the `IWorkbenchCommands` bridge — 33 intents),
  `WorkbenchSession` (the pass composition with the IK solver factory), `RetargetBaker` (the
  pipeline bake to `AnimationClipData`/asset), `TrackSamplerAdapter` (the
  `IAnimationSampler` over the Animation.Unity samplers), `CurveSceneHandles` +
  `CurveSceneHandleMath` (the Curves-tab scene handles), `PreviewSession` (the non-destructive
  preview), `RetargetSceneOverlay` (the SceneView bone-picker/preview/scrubber surface).
- `Tests/EditMode/`: the 7 UnityLayer fixtures (62 tests at the pin) + the re-hosted
  `RetargetTestRigs` helper subset (`RotX` + `AngleBetween`).