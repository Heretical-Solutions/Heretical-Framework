# com.hereticalsolutions.animation.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework animation bridges.

- Ported from `Assets/Scripts/Framework/Animation.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  consumer-facing doc rewrites recorded in the module's `migration.json`; the two empty
  placeholder namespace files are dropped — no public API; the source asmdefs are replaced
  by the authored CoreCLR asmdefs).
- Runtime assembly: `Heretical.Animation.Unity.CoreCLR`; editor assembly:
  `Heretical.Animation.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Animation.Unity/src/com.hereticalsolutions.animation.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.animation.unity` and must not be installed together with this one.

## Dependencies (Option C)

A UPM package cannot resolve its own dependencies. The consuming project installs the
framework NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.Animation.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Animation` `0.1.0-alpha.1`
- `HereticalSolutions.Math` `0.1.0-alpha.1`

and one UPM co-install dependency:

- `com.hereticalsolutions.math.unity.coreclr` `0.1.0-alpha.1` (the
  `Heretical.Math.Unity.CoreCLR` conversions used by the curve interop and the sink)

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference. Both asmdefs also carry
`Heretical.Math.Unity.CoreCLR` + `Unity.Mathematics` references per the D-111 extension-group
rule: the shared-namespace `UnityConversions` + `MathematicsConversions` group's binding closure
spans `HereticalSolutions.Math.dll` (enforced — control-compile CS0012) and the
Unity.Mathematics types. No vendored DLLs (owner rule 2026-12-12, D-105).

## Contents

- `Runtime/`: `AnimationClipConverter` (`AnimationClipData` to `AnimationClip` via
  `AnimationClip.SetCurve`, custom channels reported as skipped), `AnimationCurveInterop`
  (engine-agnostic `FloatCurveT`/`Vec3Curve`/`QuatCurve` to `AnimationCurve`, including the
  euler-unrolled quaternion export and the component-curve merge import), `UnityClipSink`
  (the `IClipOutputSink` writing sampled local TRS onto a `Transform` hierarchy).
- `Editor/`: `AnimationClipAssetWriter` (clip data to `AnimationClip` asset via
  `AnimationUtility`, with constant-curve pruning, loop propagation, events, and
  euler-unrolled or quaternion rotation export), `AnimationModeSampler` and
  `PlayableGraphSampler` (deterministic editor-time clip samplers with disposal contracts),
  `HumanoidClipImporter` (best-effort humanoid clip to `AnimationClipData`), and the
  `RotationExportMode` enum.