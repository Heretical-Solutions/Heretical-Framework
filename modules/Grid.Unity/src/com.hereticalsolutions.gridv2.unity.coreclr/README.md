# com.hereticalsolutions.gridv2.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework GridV2 stack.

- Ported from `Assets/Scripts/Framework/GridV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (namespace normalised: `V2` stripped per D-015).
- Runtime assembly: `Heretical.GridV2.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/GridV2.Unity/src/com.hereticalsolutions.gridv2.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.gridv2.unity` and must not be installed
  together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Grid.Interfaces` `0.1.0-alpha.1`

The asmdef `precompiledReferences` are bare `.dll` names resolved against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by the editor and
needs no reference.

## Contents

- `Runtime/`: `GridPlacementConversions` (Unity <-> System.Numerics conversions for Vector2/Vector3/Quaternion plus `FromUnity` Transform+tile-size GridPlacement construction) and `Gizmos/GridDebugDraw` (boundary/interior grid lines and connection lines/spheres via UnityEngine.Gizmos, colored per `GridConnectionKind`).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.
