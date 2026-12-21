# com.hereticalsolutions.persistence.unity.editor

Unity 7 CoreCLR **editor-only** adapter for the Heretical Framework persistence stack.

- Ported from `Assets/Scripts/Framework/PersistenceV3.Unity.Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation-suffix strip
  (namespace `HereticalSolutions.Persistence.V3.Unity.Editor` →
  `HereticalSolutions.Persistence.Unity.Editor`, matching the landed engine-independent
  package) and the D-049 cleanup of the V3 doc reference. The builder extensions' return type
  is retargeted to the landed `ISerializationCommandBuilder` (the landed
  `SerializationCommandBuilder.AsMedium` returns the merged interface) — see
  `docs/migration/modules/persistence-unity-editor.md`.
- Editor assembly: `Heretical.Persistence.Unity.Editor.CoreCLR`
  (`includePlatforms: ["Editor"]`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Persistence.Unity.Editor/src/com.hereticalsolutions.persistence.unity.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies (Option C)

This package is **standalone**: the four bodies reference no runtime-adapter types (the source
asmdef's `PersistenceV3.Unity` reference is excluded per declare-what-you-use — verified zero
body uses), so **no UPM co-install dependency is declared**. A UPM package cannot resolve its
own NuGet dependencies; the consuming project installs the framework NuGet packages at the
project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Persistence.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Persistence` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` (transitive via `HereticalSolutions.Persistence`;
  listed explicitly because the asmdef references its DLL — the landed `SerializationCommandBuilder`
  derives from `ABuilder<TContext>` and the compiler must resolve the base hierarchy)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdef references the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEditor` is provided by the editor and needs no reference.

Consumers wanting the full editor+runtime persistence stack install the sibling runtime
adapter `com.hereticalsolutions.persistence.unity.coreclr` alongside this package (co-install
at the consumer level; not declared, because this package does not use its types).

## Contents

- `Editor/Factories/`: `PersistenceFactoryUnityEditor` (builds the EditorPrefs /
  EditorPrefs-with-UUID mediums over the injected `ILoggerResolver`).
- `Editor/Mediums/`: `EditorPrefsMedium` (string-valued EditorPrefs serialization medium),
  `EditorPrefsWithUUIDMedium<TUUID>` (per-UUID namespaced EditorPrefs medium).
- `Editor/`: `SerializerBuilderExtensionsUnityEditor` (builder extensions for Unity editor
  mediums).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.