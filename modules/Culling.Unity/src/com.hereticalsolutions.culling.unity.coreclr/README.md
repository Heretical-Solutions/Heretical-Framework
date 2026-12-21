# com.hereticalsolutions.culling.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework culling stack.

- Ported from `Assets/Scripts/Framework/Culling.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (source logic byte-identical
  except the documented D-015 `SpacePartitioningV2` namespace strip recorded
  in the module's `migration.json`).
- Runtime assembly: `Heretical.Culling.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Culling.Unity/src/com.hereticalsolutions.culling.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.culling.unity` and must not be installed together
  with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot
resolve its own dependencies. The consuming project installs the framework
NuGet packages at the project level first, then this adapter:

- `HereticalSolutions.Culling.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Culling` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Frustum` `0.1.0-alpha.1`
- `HereticalSolutions.Volumes.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.SpacePartitioning.Interfaces` `0.1.0-alpha.1`

The sibling UPM adapter `com.hereticalsolutions.frustum.unity.coreclr`
(`CameraFrustumView`, installed via its own Git URL) is consumed through an
asmdef reference on the runtime assembly — an asmdef reference is not a
package dependency, and it resolves by assembly name when both adapters are
installed.

The `Runtime` asmdef references the framework DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via
the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by
the editor and needs no reference.

## Contents

- `Runtime/CameraCullingView.cs`: camera -> `CullingView` snapshot builders —
  view position from the camera transform, frustum from the composed
  view-projection matrix (via `CameraFrustumView`, Direct3D depth convention),
  layer mask zero-extended from `Camera.cullingMask` to the 64-bit item mask
  space, and the optional view-wide far band.
- `Runtime/CullableProxy.cs`: the engine-side `ICullable` bound to a
  GameObject — a serialized local-space bounds box placed by the transform
  (conservative axis-aligned AABB via the max scale component), the
  GameObject's layer as a single-bit mask, and a per-item max view distance.
- `Runtime/CullingGizmos.cs`: gizmo debug drawing for cull results —
  per-classification colors (green visible / yellow intersecting / red
  culled), wire-cube item bounds, group delta overlays, and frustum edge
  drawing for `OnDrawGizmos`.
- `Runtime/CullingGroupBehaviour.cs`: the `CullingGroup` MonoBehaviour host —
  serialized camera/view id/membership entries, `LateUpdate` evaluation
  against a cached camera frustum, and delta-event forwarding to serializable
  Unity events.
- `Tests/EditMode/`: EditMode proofs for the mask helpers, gizmo colors, the
  camera-view snapshot mapping, and the component bounds/mask surface (12
  tests; they require the Unity editor to execute).

## License

MIT. See `LICENSE.md`.