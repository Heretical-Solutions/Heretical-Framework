# HereticalSolutions.Ozz

Engine-independent base for the ozz-animation skeletal-animation runtime
(Heretical first-party fork of `guillaumeblanc/ozz-animation` 0.16.0), landed
under the 2026-12-18 owner-approved batch 10 override of the earlier Hold
disposition. The package is `net10.0`-only (D-103) and carries two source
streams, both imported without logic changes:

- `Generated/OzzC.cs` — the CppSharp-generated P/Invoke bindings (namespace
  `OzzC`) for the first-party `ozz_c` C API wrapper, imported byte-identical
  from `Heretical-Solutions/Fork-ozz-animation` at commit
  `d0554538de54e3fc23a837121b74a731f23dfb2e` (`csharp_bindings/Generated/OzzC.cs`).
- The six runtime wrappers — imported byte-identical from the Unity source
  project (`Heretical-Solutions/Heretical-Unity-Projects` at
  `e095e8099479b0028f83e968934f43380af4cd0d`,
  `Assets/Scripts/Framework/Ozz.Unity/Runtime/`) except the two documented
  D-049 doc rewrites recorded in `migration.json`:
  - `IOzzLogger` / `NullOzzLogger` — the minimal decoupled logger surface.
  - `MarshalUtils` — UTF-8/pinning helpers for the C API.
  - `OzzException` + `OzzCheck` — result-code exception surface.
  - `OzzHandles` — typed handles (skeleton/animation/track/sampling-context)
    with invalid-handle guards that never touch the native.
  - `OzzBuffers` / `OzzPlaybackLayer` — reusable per-frame scratch buffers.
  - `OzzNative` — corrected `IntPtr` P/Invoke declarations for the job
    functions whose generated array signatures do not marshal by value.

## Natives (tracked, not packaged)

The compiled natives are tracked under `lib/ozz/0.16.0/runtimes/linux-x64/native/`
with the workspace section 6.4 provenance manifest (`lib/ozz/0.16.0/manifest.json`):
`libozz_base_r.so`, `libozz_animation_r.so`, `libozz_geometry_r.so`,
`libozz_c_r.so` (SSE2 release builds, Linux-only at this snapshot). The package
carries **no native payload** (repository package-content policy); consumers
deploy the platform-appropriate native where the host loads it
(`DllImport("ozz_c_r")`). Windows natives do not exist at the source pin —
a future platform candidate.

## Unity adapter

The Unity-facing layer (ScriptableObject assets, the MonoBehaviour animator/
bone driver, `Matrix4x4` conversions, and the editor asset-builder/inspectors/
bootstrap) ships separately as the UPM adapter
`com.hereticalsolutions.ozz.unity.coreclr` (`modules/Ozz.Unity/`), which
references this package's `HereticalSolutions.Ozz.dll` at project level
(Option C).

## Known carried limitations (source behavior, owner override)

- `OzzAnimationPlayer.ComputeSkinMatrices` throws `NotImplementedException`
  at the source pin (the skinning path was never wired); the Unity adapter
  preserves it byte-identical. See the module dossiers.
- The source tracker records steps 6 (skinning), 7 (IK), 10 (concurrency),
  and 11 (demo scene) as not started, and step 8 (tracks/motion extraction)
  as partial.

## Verification

`eng/verify-module.py modules/Ozz` (locked restore, 0-warning Release build,
hermetic managed-surface tests, pack + inspect, import verify, consumer case),
`eng/import-module.py modules/Ozz --verify --source <Unity-pin>`, and
`eng/release-manifest.py --verify`. Full evidence in
`docs/migration/modules/ozz.md`.