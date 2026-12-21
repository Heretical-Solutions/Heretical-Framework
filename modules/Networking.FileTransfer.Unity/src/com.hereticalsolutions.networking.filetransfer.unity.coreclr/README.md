# com.hereticalsolutions.networking.filetransfer.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework file-transfer stack.

- Ported from `Assets/Scripts/Framework/Networking.FileTransferV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation-suffix strip
  (namespace `HereticalSolutions.Networking.FileTransfer.V2.Unity` →
  `HereticalSolutions.Networking.FileTransfer.Unity`, matching the landed engine-independent
  package) and the D-049 cleanup of the "(V2)" component-menu/MenuItem/window-title text and
  the family-name doc reference. The PlayerPrefs settings key prefix
  `Heretical.FileTransferV2.Settings.` is a runtime persistence key (behavior) and is retained
  verbatim — see `docs/migration/modules/networking-filetransfer-unity.md`.
- Runtime assembly: `Heretical.Networking.FileTransfer.Unity.CoreCLR`; editor assembly:
  `Heretical.Networking.FileTransfer.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Networking.FileTransfer.Unity/src/com.hereticalsolutions.networking.filetransfer.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.networking.filetransfer.unity` and must not be installed together
  with this one.

## Dependencies (Option C)

This package declares **no** dependencies (no UPM co-install, no NuGet-backed dependencies):
a UPM package cannot resolve its own dependencies, and none of these bodies builds a
`LoggerFactoryUnity` logger (loggers are injected). The consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Networking.FileTransfer.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Networking.FileTransfer` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine`/`UnityEditor` are provided by the editor and need no reference. The editor
asmdef carries `HereticalSolutions.Logging.Interfaces.dll` because the editor window body
carries a `using HereticalSolutions.Logging;` directive (mirroring the source asmdef's
declaration; the runtime bodies use `ILogger` directly).

## Contents

- `Runtime/`: `FileTransferUnityComposition` (settings composition root with PlayerPrefs
  persistence), `TransferClientBehaviour` (MonoBehaviour transfer-client host with
  main-thread snapshot marshalling), `MainThreadDispatcher` (thread-marshalling FIFO),
  `SnapshotMarshallingForwarder` (snapshot event bridge), `IKeyValueStore` +
  `PlayerPrefsKeyValueStore` (settings persistence seam), and
  `PlayerPrefsFileTransferSettingsStore` (PlayerPrefs-backed settings persistence).
- `Editor/`: `FileTransferEditorWindow` (plain-IMGUI transfer launch / persisted-resume
  discovery / snapshot dashboard window) and `TransferFormatting` (snapshot-only
  formatting/color helpers).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.