# com.hereticalsolutions.allocationsv2.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework AllocationsV2 stack.

- Ported from `Assets/Scripts/Framework/AllocationsV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (namespace normalised: `V2` stripped per D-015).
- Runtime assembly: `Heretical.AllocationsV2.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/AllocationsV2.Unity/src/com.hereticalsolutions.allocationsv2.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.allocationsv2.unity` and must not be installed
  together with this one.

## Dependencies

This package declares **no dependencies at all**: the landed body uses only UnityEngine types
(`GameObject`, `Transform`, `Component`, `Object.Instantiate`) supplied by the editor. No
framework NuGet package is required by this adapter, and the asmdef carries no
`precompiledReferences` (declare-what-you-use). A consuming project installs the
`HereticalSolutions.Allocations*` packages at the project level only when it consumes the
allocation pipeline itself — outside this adapter's scope.

## Contents

- `Runtime/Factories/`: `UnityAllocationDelegates` — Unity-specific allocation delegate adapters for method-group conversion: `InstantiatePrefabAllocationDelegate` (prefab, with and without parent) and `InstantiateComponentAllocationDelegate<T>` (component, with and without parent, returning the instantiated component directly).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.
