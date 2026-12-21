# com.hereticalsolutions.quests.unity.coreclr

Unity 7 CoreCLR profile adapter for the engine-independent Heretical Framework
quest runtime (`HereticalSolutions.Quests`).

- Ported from `Assets/Scripts/Framework/Quests.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (byte-identical sources; the
  pinned `.meta` GUIDs of the two files and their two subfolders are preserved).
- Runtime assembly: `Heretical.Quests.Unity.CoreCLR`.
- The agnostic core is provided by the consuming project at the **project level**:
  the project installs the `HereticalSolutions.Quests` NuGet package (`0.1.0-alpha.1`,
  net10.0) **first** — it pulls its first-party dependencies
  (`HereticalSolutions.Repositories`, `HereticalSolutions.Repositories.Interfaces`,
  `HereticalSolutions.Logging`, `HereticalSolutions.Logging.Interfaces`,
  `HereticalSolutions.MVVM`, `HereticalSolutions.MVVM.Interfaces`) through its own
  declared dependencies — then installs this adapter. The assembly definition's
  `precompiledReferences` resolve against the project-provided DLLs through the
  generated `ReferencePath` bridge (`eng/unity-nuget-reference-path.py`,
  `docs/migration/upm-distribution.md` §9). No vendored DLLs.
- UPM dependency: `com.hereticalsolutions.logging.unity.coreclr` (`0.1.0-alpha.1`),
  because `UnityQuestsFactory` builds its logger through `LoggerFactoryUnity`
  (the Logging adapter's Unity logger factory).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile is a separate package and must not be
  installed together with this one.

License: MIT, see LICENSE.md.
