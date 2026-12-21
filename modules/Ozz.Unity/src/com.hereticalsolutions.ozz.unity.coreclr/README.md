# com.hereticalsolutions.ozz.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework ozz-animation stack.

- Ported from `Assets/Scripts/Framework/Ozz.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except
  the documented D-049 doc rewrite recorded in the module's `migration.json`).
- Runtime assembly: `Heretical.Ozz.Unity.CoreCLR`; editor assembly:
  `Heretical.Ozz.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Ozz.Unity/src/com.hereticalsolutions.ozz.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.ozz.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet package at the project
level first, then this adapter:

- `HereticalSolutions.Ozz` `0.1.0-alpha.1` (the engine-independent base: the `OzzC`
  bindings + runtime wrappers)

The `Runtime` and `Tests/EditMode` asmdefs reference the base DLL by bare name through
`precompiledReferences`; it resolves against the project-provided DLL via the generated
ReferencePath bridge (`docs/migration/upm-distribution.md` section 9). `UnityEngine` is
provided by the editor and needs no reference.

The compiled natives (`libozz_base_r.so`, `libozz_animation_r.so`,
`libozz_geometry_r.so`, `libozz_c_r.so` — linux-x64) are **not** carried in this package.
Deploy them where the host loads them: in the Unity editor the source project's
`Assets/Plugins/OzzAnimation/` PluginImporter preloads apply; for a consuming project,
copy the natives from the product's `lib/ozz/0.16.0/runtimes/linux-x64/native/` into the
project (e.g. `Assets/Plugins/OzzAnimation/`) with the same preload settings.

## Contents

- `Runtime/`: `OzzSkeletonAsset` / `OzzAnimationAsset` (the ScriptableObject binary
  asset surfaces), `OzzAnimationPlayer` (the pure-C# sampler: sample → blend →
  local-to-model), `OzzAnimatorComponent` (the MonoBehaviour host),
  `OzzBoneTransformDriver` (the bone-writeback driver), `OzzMathConvert` (the
  Unity <-> ozz conversions), and the assembly marker.
- `Editor/`: `OzzAssetBuilder` (the binary asset builder), `OzzAssetEditors` (the
  custom inspectors), `OzzRuntimeBootstrap` (the binding-resolution probe +
  asset-validation hook), and the editor asmdef.
- `Tests/EditMode/`: conversion round-trips + asset guard tests (hermetic; no
  native calls).

## Known carried limitations (source behavior)

- `OzzAnimationPlayer.ComputeSkinMatrices` throws `NotImplementedException` at the
  source pin (the skinning path was never wired); preserved byte-identical. The
  animator's `_skinMatrices` path therefore cannot complete; bone-driving and
  CPU-skinning consumers are affected. See the module dossier.
- Linux-only natives at this snapshot (the Windows plugin gate is a source-tracker
  TODO); Windows deployment is a future candidate.

Full provenance, verification, and pending owner actions:
`docs/migration/modules/ozz-unity.md` in the product repository.