# com.hereticalsolutions.screenrecording.editor

Unity 7 CoreCLR **editor-only** adapter for the Heretical Framework screen
recording stack — the landed `ScreenRecording.Editor` family: the FFmpeg
bootstrapper menu, the native-plugin import configurator, and the recorder
inspector.

- Ported from `Assets/Scripts/Framework/ScreenRecordingV2.Editor/` at source
  pin `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation
  strip (namespace `HereticalSolutions.ScreenRecording.V2.Editor` →
  `HereticalSolutions.ScreenRecording.Editor`; menu paths
  `Tools/Heretical Solutions/V2/Screen Recording/...` →
  `Tools/Heretical Solutions/Screen Recording/...`) and the D-049 doc/menu-path
  alignment. The manifest asset path moves from the source monolith's
  `Assets/Scripts/Framework/FFmpeg/ffmpeg-manifest.json` to the product-neutral
  `Assets/Plugins/FFmpeg/ffmpeg-manifest.json` (alongside the attachable
  binaries). The `.cs.meta` sidecars keep their pinned Unity-generated GUIDs.
  See `docs/migration/modules/screenrecording-editor.md`.
- Editor assembly: `Heretical.ScreenRecording.Editor.CoreCLR`
  (`includePlatforms: ["Editor"]`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/ScreenRecording.Editor/src/com.hereticalsolutions.screenrecording.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).

## Dependencies (Option C)

A UPM package cannot resolve its own NuGet dependencies; the consuming project
installs the framework NuGet packages at the project level first (native
MSBuild NuGet), then this adapter:

- `HereticalSolutions.ScreenRecording.Encoder.FFmpeg` `0.1.0-alpha.1` —
  supplies `FFmpegBootstrapper`, `FFmpegManifest`, `FFmpegEnvironment`,
  `FFmpegLibraryVersions` (the engine-independent bootstrap/validation core the
  menu fronts).
- `Newtonsoft.Json` `13.0.3` — the manifest deserializer the source menu used
  (`JsonConvert.DeserializeObject<FFmpegManifest>`); an existing product pin
  (direct exact pin in `Directory.Packages.props`, MIT —
  `licenses/Newtonsoft.Json-13.0.3-LICENSE.txt`).

The asmdef references the runtime adapter assembly
`Heretical.ScreenRecording.Unity.CoreCLR` (the inspector custom-editor target
`ScreenRecorderBehaviour` lives there). Framework DLLs are referenced by bare
name through `precompiledReferences` and resolve against the project-provided
DLLs via the generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` §9). `UnityEditor`/`UnityEngine` are
provided by the editor. `HereticalSolutions.ScreenRecording.Interfaces` and
`HereticalSolutions.ScreenRecording` are **not** referenced: the three editor
bodies use no types from them (declare-what-you-use, D-005 — the source asmdef
listed them; zero body uses verified).

## Consumer setup

1. Install the project-level NuGet packages above, plus the runtime stack
   (`HereticalSolutions.ScreenRecording.Interfaces`,
   `HereticalSolutions.ScreenRecording`,
   `HereticalSolutions.ScreenRecording.Encoder.FFmpeg`) and the runtime UPM
   adapters (`com.hereticalsolutions.screenrecording.unity.coreclr`,
   `com.hereticalsolutions.screenrecording.capture.unity.coreclr`,
   `com.hereticalsolutions.screenrecording.audio.unity.coreclr`).
2. Copy `ffmpeg-manifest.json` from the
   `HereticalSolutions.ScreenRecording.Encoder.FFmpeg` module
   (`content/ffmpeg-manifest.json`) into the project at
   `Assets/Plugins/FFmpeg/ffmpeg-manifest.json`.
3. Menu **Tools > Heretical Solutions > Screen Recording > FFmpeg**:
   - *Install/Repair FFmpeg (this platform)* — downloads the pinned bundle for
     the editor's RID, verifies archive + per-file SHA-256, extracts, and
     refreshes the asset database.
   - *Install FFmpeg: win-x64 / linux-x64* — explicit-RID installs.
   - *Verify FFmpeg (this platform)* — verifies the installed set against the
     manifest without downloading.
   - *Validate FFmpeg Environment (ABI + encoders)* — loads the wrapper, checks
     the ABI majors and encoder availability (required `libvpx-vp9`; GPL
     `libx264`/`libx265` must be absent).
4. Menu **Tools > Heretical Solutions > Screen Recording > Configure Plugin
   Import Settings** — re-applies `PluginImporter` settings to every native
   under `Assets/Plugins/FFmpeg/<rid>/` (runs automatically on editor load via
   `[InitializeOnLoad]`), and disables stale `ffmpeg_wrapper` copies elsewhere
   in the project.

## Contents

- `Editor/FFmpegBootstrapperMenu` — the editor menu front-end for the
  bootstrapper and environment validator (Unity path resolution, console
  reporting, main-thread marshalling for the async install).
- `Editor/FFmpegPluginImporter` — `[InitializeOnLoad]` `PluginImporter`
  configuration for the attached natives (per-RID platform enablement, CPU/OS
  editor data normalization, stale-wrapper collision disabling).
- `Editor/ScreenRecorderBehaviourEditor` — the `ScreenRecorderBehaviour`
  inspector: FFmpeg environment status (installed / ABI-valid / encoders) and
  one-click validate/install-repair buttons.

## Tests

The source folder carries no tests; none are authored. The engine-independent
bootstrap/validation core carries the headless test suite
(`modules/ScreenRecording.Encoder.FFmpeg/tests/`). If editor tests are added
later, they compile only when the consuming project lists the package under
`"testables"` in `Packages/manifest.json`.

## License

MIT. See `LICENSE.md`. The FFmpeg natives this adapter installs are attachable
third-party binaries, not conveyed by this package — see the
`HereticalSolutions.ScreenRecording.Encoder.FFmpeg` module and
`licenses/FFmpeg-*` for the license election record.
