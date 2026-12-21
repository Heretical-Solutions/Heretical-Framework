# com.hereticalsolutions.frustum.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework frustum stack.

- Ported from `Assets/Scripts/Framework/Frustum.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical except the
  documented D-015 `SpacePartitioningV2` namespace strip and the D-049 constructor-doc
  completion recorded in the module's `migration.json`).
- Runtime assembly: `Heretical.Frustum.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Frustum.Unity/src/com.hereticalsolutions.frustum.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.frustum.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project
level first, then this adapter:

- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`

The `Runtime` asmdef references the framework DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md`
section 9). `UnityEngine` is provided by the editor and needs no reference.

## Contents

- `Runtime/CameraFrustumView.cs`: the live-pull `IFrustumView` over a Unity `Camera`
  (reads `Camera.projectionMatrix * Camera.worldToCameraMatrix`, Direct3D depth convention,
  version-stamped change detection, `MarkDirty`/`Update`).
- `Runtime/Conversions.cs`: `FrustumUnityConversions` — engine-agnostic <-> UnityEngine
  value conversions (vectors, quaternions, matrices, planes, bounds, six-plane frustum
  import/export).
- `Runtime/FrustumGizmos.cs`: `FrustumGizmos` — frustum wireframe, plane, corner, and
  depth-split gizmo drawing helpers for `OnDrawGizmos`.

No tests are authored in this package; the camera-frustum smoke tests are a pending owner
action (they require the Unity editor).

## License

MIT. See `LICENSE.md`.