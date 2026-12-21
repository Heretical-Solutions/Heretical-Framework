# com.hereticalsolutions.synchronization.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework Synchronization V2 time stack.

- Ported from `Assets/Scripts/Framework/SynchronizationV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 namespace normalization
  `HereticalSolutions.Synchronization.V2.Unity` -> `HereticalSolutions.Synchronization.Unity`
  (generation suffix stripped; the landed engine-independent core is
  `HereticalSolutions.Synchronization.Time`, not a V2 name).
- Runtime assembly: `Heretical.Synchronization.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/SynchronizationV2.Unity/src/com.hereticalsolutions.synchronization.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.synchronization.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Synchronization.Time` `0.1.0-alpha.1` (the TimeUpdater/TickUpdater
  implementations and `TimeUpdaterFactory`; brings its transitive contract packages)
- `HereticalSolutions.Synchronization.Time.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Synchronization.Interfaces` `0.1.0-alpha.1`
  (the `ISynchronizable`/`ISynchronizableWithDelta<float>` contracts whose `Synchronize`
  members the behaviour calls through `ITickUpdater`/`ITimeUpdater`)
- `HereticalSolutions.LifetimeManagement.Interfaces` `0.1.0-alpha.1` (the `ICleanuppable`
  contract the behaviour implements)

and installs the UPM runtime companion

- `com.hereticalsolutions.synchronization.unity.interfaces.coreclr` `0.1.0-alpha.1` — the
  `ISynchronizationManager` contract this behaviour implements. This package declares it in its
  `dependencies`; UPM resolves version dependencies only from a UPM registry or an embedded
  package, so the consumer supplies it by Git URL or embeds it alongside this package (both are
  batch-10 siblings landing from `modules/SynchronizationV2.Unity.Interfaces/`).

The asmdef references the framework DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by the editor and
needs no reference.

## Contents

- `Runtime/SynchronizationManagerBehaviour.cs`: the MonoBehaviour that builds the six root
  updaters (`TimeUpdaterFactory`), pumps them from `FixedUpdate`/`Update`/`LateUpdate` with
  unscaled deltas, warns once on an uninitialized pump, and cleans up/disposes the tree on
  destroy.

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.