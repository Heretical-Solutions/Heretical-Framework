# com.hereticalsolutions.synchronization.unity.interfaces.coreclr

Unity 7 CoreCLR profile contracts package for the Heretical Framework Synchronization V2 time
stack.

- Ported from `Assets/Scripts/Framework/SynchronizationV2.Unity.Interfaces/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 namespace normalization
  `HereticalSolutions.Synchronization.V2.Unity` -> `HereticalSolutions.Synchronization.Unity`
  (generation suffix stripped; the landed engine-independent core is
  `HereticalSolutions.Synchronization.Time.Interfaces`, not a V2 name).
- Runtime assembly: `Heretical.Synchronization.Unity.Interfaces.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/SynchronizationV2.Unity.Interfaces/src/com.hereticalsolutions.synchronization.unity.interfaces.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.synchronization.unity.interfaces` and must not be installed together
  with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed and no UPM dependencies**: a UPM package cannot resolve
its own dependencies. The consuming project installs the framework NuGet package at the project
level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Synchronization.Time.Interfaces` `0.1.0-alpha.1` (the `ITickUpdater` /
  `ITimeUpdater` contracts the interface exposes)

The sibling runtime adapter `com.hereticalsolutions.synchronization.unity.coreclr`
`0.1.0-alpha.1` (`modules/SynchronizationV2.Unity/`, batch-10 sibling) declares THIS package as
its co-install dependency — install both together when using the Unity MonoBehaviour.

The asmdef references the framework DLL by bare name through
`precompiledReferences`; it resolves against the project-provided DLL via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). No vendored DLLs.

## Contents

- `Runtime/ISynchronizationManager.cs`: the contract exposing the six root synchronization
  updaters (a tick updater and a float-delta time updater per FixedUpdate / Update / LateUpdate
  phase; roots use unscaled deltas).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.