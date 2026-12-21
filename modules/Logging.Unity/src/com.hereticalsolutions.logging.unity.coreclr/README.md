# com.hereticalsolutions.logging.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework logging stack.

- Ported from `Assets/Scripts/Framework/Logging.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (byte-identical sources).
- Runtime assembly: `Heretical.Logging.Unity.CoreCLR`.
- The agnostic core is provided by the consuming project at the **project level**:
  the project installs the `HereticalSolutions.Logging` and
  `HereticalSolutions.Logging.Interfaces` NuGet packages (`0.1.0-alpha.1`, net10.0)
  via native MSBuild NuGet **first**, then installs this adapter. The assembly
  definition's `precompiledReferences` resolve against the project-provided DLLs
  through the generated `ReferencePath` bridge (`eng/unity-nuget-reference-path.py`,
  `docs/migration/upm-distribution.md` §9). No UPM dependencies; no vendored DLLs.
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile is a separate package and must not be
  installed together with this one.

License: MIT, see LICENSE.md.
