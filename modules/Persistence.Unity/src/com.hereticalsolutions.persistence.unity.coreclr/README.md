# com.hereticalsolutions.persistence.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework persistence stack.

- Ported from `Assets/Scripts/Framework/PersistenceV3.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation-suffix strip
  (namespace `HereticalSolutions.Persistence.V3.Unity` → `HereticalSolutions.Persistence.Unity`,
  matching the landed engine-independent package) and the D-049 cleanup of the V3/V1 doc
  references and the CreateAssetMenu paths. The builder extensions' return type is retargeted
  to the landed `ISerializationCommandBuilder` (the landed
  `SerializationCommandBuilder.WithPath`/`AsMedium` return the merged interface) — see
  `docs/migration/modules/persistence-unity.md`.
- Runtime assembly: `Heretical.Persistence.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Persistence.Unity/src/com.hereticalsolutions.persistence.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.persistence.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no** dependencies (no UPM co-install, no NuGet-backed dependencies):
a UPM package cannot resolve its own dependencies, and the factory takes an injected
`ILoggerResolver` (no `LoggerFactoryUnity` usage in these bodies). The consuming project
installs the framework NuGet packages at the project level first (native MSBuild NuGet), then
this adapter:

- `HereticalSolutions.Persistence.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Persistence` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` (transitive via `HereticalSolutions.Persistence`;
  listed explicitly because the asmdef references its DLL)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef references the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`HereticalSolutions.Builders.dll` is carried because the landed `SerializationCommandBuilder`
derives from `ABuilder<TContext>` (in that package) and the compiler must resolve the base
hierarchy to bind `WithPath`/`AsMedium` (CS0012 avoidance). `UnityEngine` is provided by the
editor and needs no reference.

## Contents

- `Runtime/`: `PersistenceFactoryUnity` (the Unity persistence factory: builds a PlayerPrefs
  medium over the injected `ILoggerResolver`), `PlayerPrefsMedium` (string-valued PlayerPrefs
  serialization medium with the documented block-operation rejection),
  `FileAtApplicationDataPathSettings` / `FileAtPersistentDataPathSettings` (path settings over
  `Application.dataPath` / `Application.persistentDataPath`), their `ScriptableObject` wrappers
  (`ApplicationDataFilePathSettings` / `PersistentDataFilePathSettings`), and
  `SerializerBuilderExtensionsUnity` (builder extensions for Unity mediums and path settings).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.