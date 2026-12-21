# com.hereticalsolutions.videoplayer.editor

Unity 7 CoreCLR **editor-only** adapter for the Heretical Framework VideoPlayer stack —
the landed `VideoPlayer.Editor` family: the LibVLC bootstrapper menu, the serializable
libvlc manifest model, the Unity-independent bootstrap/download/extract core, and the
native-plugin import configurator.

- Ported from `Assets/Scripts/Framework/VideoPlayerV2.Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation strip (namespace
  `HereticalSolutions.VideoPlayer.V2.Editor` → `HereticalSolutions.VideoPlayer.Editor`;
  menu paths `Tools/Heretical Solutions/V2/Video Player/LibVLC/...` →
  `Tools/Heretical Solutions/Video Player/LibVLC/...`; temp-cache token `vpv2_libvlc` →
  `videoplayer_libvlc`) and the D-049 doc/menu-path alignment. The manifest asset path
  moves from the source monolith's
  `Assets/Scripts/Framework/VideoPlayerV2/libvlc-manifest.json` to the product-neutral
  `Assets/Plugins/libvlc/libvlc-manifest.json` (alongside the installed binaries). The
  `.cs.meta` sidecars keep their pinned Unity-generated GUIDs. See
  `docs/migration/modules/videoplayer-editor.md`.
- Editor assembly: `Heretical.VideoPlayer.Editor.CoreCLR`
  (`includePlatforms: ["Editor"]`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/VideoPlayer.Editor/src/com.hereticalsolutions.videoplayer.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies (Option C)

A UPM package cannot resolve its own NuGet dependencies; the consuming project installs the
framework NuGet packages at the project level first (native MSBuild NuGet), then this adapter:

- `Newtonsoft.Json` `13.0.3` — the manifest deserializer the source menu used
  (`JsonConvert.DeserializeObject<LibVLCManifest>`); an existing product pin (direct exact
  pin in `Directory.Packages.props`, MIT — `licenses/Newtonsoft.Json-13.0.3-LICENSE.txt`).

The asmdef references **no first-party assemblies**: the four editor bodies use no types from
the VideoPlayer stack (declare-what-you-use, D-005 — the source asmdef listed the dropped
`Core` umbrella and `Heretical.Logging.Interfaces`; zero body uses verified). Framework DLLs
are referenced by bare name through `precompiledReferences` (`Newtonsoft.Json.dll`) and
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` §9).
`UnityEditor`/`UnityEngine` are provided by the editor.

## Consumer setup

1. Install `Newtonsoft.Json` `13.0.3` at the project level, then this adapter.
2. Copy `libvlc-manifest.json` from this module (`content/libvlc-manifest.json`) into the
   project at `Assets/Plugins/libvlc/libvlc-manifest.json`.
3. Menu **Tools > Heretical Solutions > Video Player > LibVLC**:
   - *Install LibVLC (this platform)* — downloads the pinned VideoLAN package for the
     editor's RID, extracts the `runtimes/<rid>/native/` payloads into
     `Assets/Plugins/libvlc/<rid>/`, and refreshes the asset database.
   - *Install LibVLC: win-x64 / osx-x64* — explicit-RID installs
     (`VideoLAN.LibVLC.Windows` 3.0.23.1 / `VideoLAN.LibVLC.Mac` 3.1.3.1).
   - *Verify LibVLC (this platform)* — verifies the installed set against the manifest
     without downloading. Linux is verify-only: the bootstrapper validates a system VLC
     install (`libvlc.so.5` on the loader path) or a manually placed bundle under
     `Assets/Plugins/libvlc/linux-x64/` (no official VideoLAN Linux NuGet exists).
4. Call `LibVLCPluginImporter.ConfigureAll()` (e.g. from your own editor script or menu) to
   apply `PluginImporter` platform settings to every native under
   `Assets/Plugins/libvlc/<rid>/` (per-RID OS enablement + CPU data; idempotent). The source
   ships this as a public utility with no automatic invocation hook.
5. To actually play video, install the runtime stack at the consumer level:
   `HereticalSolutions.VideoPlayer` + `HereticalSolutions.VideoPlayer.Interfaces`
   `0.1.0-alpha.1`, `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`, and the UPM
   adapters `com.hereticalsolutions.videoplayer.unity.coreclr` +
   `com.hereticalsolutions.logging.unity.coreclr`. `UnityVideoPlayerFactory.UnityLibraryPaths`
   probes `Assets/Plugins/libvlc/<rid>` — exactly where this tooling installs the natives.

## Third-party natives (license facts)

The install menu items download **LGPL-2.1-or-later** VideoLAN native libvlc packages into
the consumer project at the user's direction. This package conveys no natives and no
LibVLCSharp payload — it is a first-party MIT tool, and the compiled assembly has zero
LibVLCSharp consumption (verified by body census). Consumers deploying the downloaded
natives carry the LGPL obligations (modify/replace rights, license text, stripping GPL
encoder plugins from any redistributed `plugins/` tree); the native-distribution posture is
a pending owner decision recorded in `docs/migration/modules/videoplayer-editor.md`.

## Contents

- `Editor/LibVLCBootstrapper` — the Unity-independent bootstrap core: manifest-driven
  verify/install, nuget.org download with caching, nupkg (zip) extraction of the
  `runtimes/<rid>/native/` payloads, Linux system/manual-bundle verification.
- `Editor/LibVLCBootstrapperMenu` — the editor menu front-end (Unity path resolution,
  manifest load, console reporting, asset-database refresh after install).
- `Editor/LibVLCManifest` — the serializable `libvlc-manifest.json` model (schemaVersion 1)
  parsed with Newtonsoft.Json.
- `Editor/LibVLCPluginImporter` — `PluginImporter` platform-settings utility for the
  installed natives (per-RID OS enablement, CPU/OS data; idempotent).

## Tests

The source folder carries no tests; none are authored. `LibVLCBootstrapper` is
Unity-independent but lands in the editor package per the source family shape (this UPM
module has no dotnet test host); headless exercise of the verify/manifest paths is a
recorded follow-up candidate. If editor tests are added later, they compile only when the
consuming project lists the package under `"testables"` in `Packages/manifest.json`.

## License

MIT. See `LICENSE.md`. The native libvlc binaries this adapter installs are third-party
LGPL-2.1-or-later VideoLAN packages, not conveyed by this package — see
`docs/migration/third-party-ledger.md` and `docs/migration/modules/videoplayer-editor.md`
for the license facts and the pending owner decision.