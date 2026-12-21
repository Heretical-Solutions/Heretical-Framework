# com.hereticalsolutions.linter.unity.editor

Unity 7 CoreCLR **editor-only** adapter for the Heretical Framework linter tooling —
the landed `Linter.Unity` family: the selective-lint invoker menu and the
selectable-results editor window.

- Ported from `Assets/Scripts/Framework/Linter.Unity/Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. `SelectiveLinterWindow.cs` lands
  byte-identical (framework-independent); `LinterInvoker.cs` is reworked onto the
  landed Persistence/Logging APIs (owner decision 2026-12-21: bounded rework, not a
  redesign — see `docs/migration/modules/linter-unity.md`). The `.cs.meta` sidecars
  keep their pinned Unity-generated GUIDs. The source `Linter.Unity.Editor.asmdef`
  is excluded (it references the discarded `Core` umbrella); the CoreCLR asmdef is
  authored fresh. Authored metas use the deterministic path-based GUID scheme
  (`sha256("HereticalSolutions.UPM:<upm-name>:<package-relative-path>")[:32]`,
  `eng/pack-unity-dependencies.py`); all GUIDs verified unique across the product.
- Editor assembly: `Heretical.Linter.Unity.CoreCLR`
  (`includePlatforms: ["Editor"]`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Linter.Unity/src/com.hereticalsolutions.linter.unity.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies (Option C)

A UPM package cannot resolve its own NuGet dependencies; the consuming project
installs the framework NuGet packages at the project level first (native MSBuild
NuGet), then the runtime UPM adapters this package references, then this adapter:

- `HereticalSolutions.Linter` `0.1.0-alpha.1` — the engine-independent
  `DotnetLinter` core the invoker drives (`DiagnoseAsync`/`FixAsync`, including the
  project-local `Linter.CustomRules` analyzer-source compilation).
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1` — `ILogger`, `ESeverity`,
  `ILogSink`, `ILoggerResolver`.
- `HereticalSolutions.Logging.Persistence` `0.1.0-alpha.1` — `LoggerPersistenceFactory`
  and the `FileSink` log sink.
- `HereticalSolutions.Persistence.Interfaces` `0.1.0-alpha.1` — `ISerializer` and the
  command-builder surface the log-sink re-point runs through.
- `HereticalSolutions.Persistence` `0.1.0-alpha.1` — `PersistenceFactory`.
- `HereticalSolutions.Repositories.Interfaces` `0.1.0-alpha.1` — `IRepositoryFactory`
  (the `RepositoryFactory` base hierarchy).
- `HereticalSolutions.Repositories` `0.1.0-alpha.1` — `RepositoryFactory`.

UPM co-installs (asmdef references): `com.hereticalsolutions.logging.unity.coreclr`
(`LoggerFactoryUnity`) and `com.hereticalsolutions.persistence.unity.coreclr`
(`FileAtApplicationDataPathSettings`).

The asmdef `precompiledReferences` (bare `.dll` names) resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`; `docs/migration/upm-distribution.md` §9). No
vendored DLLs (owner rule 2026-12-12, D-105).

## Consumer setup

1. Install the seven NuGet packages above at the project level, then the two UPM
   runtime adapters, then this adapter (Git URL above).
2. Run the ReferencePath generator (`eng/unity-nuget-reference-path.py`) so the
   asmdef `precompiledReferences` resolve against the project-provided DLLs.
3. Menu **Tools > Heretical Solutions > Core > Linter**:
   - *Lint Project* / *Fix Project* — run the linter over the project. The custom
     analyzer source directory is hardcoded to `Assets/Scripts/Framework/Linter.CustomRules`
     (source design, owner-accepted 2026-12-21); the landed `DotnetLinter` compiles the
     `*.cs.txt` files found there at lint time.
   - *Diagnose File* / *Diagnose Folder* — single-file/folder diagnosis.
   - *Diagnose/Fix files selectively* / *Diagnose/Fix folders selectively* — open
     the selective-results window and lint the checked items.
4. With `LOG_TO_FILE` enabled (source default), each run re-points the log sink at a
   fresh `Linter logs/<timestamp>.log` file under the project root (next to
   `Assets/`) through the landed serializer command stack.

## Known limitations

- The `com.hereticalsolutions.persistence.unity.coreclr` co-install currently carries
  a pre-existing cross-assembly compile defect (`FileAtApplicationDataPathSettings`
  / `FileAtPersistentDataPathSettings` call the `internal`
  `PersistencePathExtensions.SanitizePath` — CS1061); Unity-side compilation of that
  package is blocked until the owner lands a fix. This adapter consumes
  `FileAtApplicationDataPathSettings` per the source design; see
  `docs/migration/modules/linter-unity.md` for the precise residual and fix options.
- `SelectiveLinterWindow.GetRelativePath` carries the source's case-insensitive
  prefix comparison (a case mismatch on case-sensitive file systems returns the
  absolute path instead of a relative one); migrated as-is per the source design.
- No dotnet test host: this is a UPM source package; Unity-side compile/menu
  verification is a pending owner action.

## Contents

- `Editor/LinterInvoker.cs` — the selective-lint invoker: menu items, the landed
  persistence/logging file-sink logger construction, per-run log re-pointing, and
  the `DotnetLinter` diagnose/fix execution.
- `Editor/SelectiveLinterWindow.cs` — the modal checkbox window for selecting files
  or folders to lint (framework-independent, byte-identical to the pin).
- `Editor/Heretical.Linter.Unity.CoreCLR.asmdef` — the editor-only assembly definition
  (Option-C precompiled references).

## License

MIT. See `LICENSE.md`. The `Linter.CustomRules` analyzer sources the consumer keeps in
their project are first-party consumer content, not conveyed by this package.