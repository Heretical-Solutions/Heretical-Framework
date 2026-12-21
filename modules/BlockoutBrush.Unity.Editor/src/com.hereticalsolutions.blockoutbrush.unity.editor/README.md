# com.hereticalsolutions.blockoutbrush.unity.editor

Unity 7 CoreCLR **editor-only** adapter for the Heretical Framework blockout-brush tool,
split out of the runtime adapter's package on 2026-12-21 (owner-authorized module-boundary
restructuring; the editor sources originally landed under PR #245 inside
`com.hereticalsolutions.blockoutbrush.unity.coreclr` and were re-homed here).

- Ported from `Assets/Scripts/Framework/BlockoutBrush.Unity.Editor/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (11 sources: 8 at the folder root + 3 under
  `SceneViewTools/`). All 11 `.cs.meta` GUIDs and the `SceneViewTools` folder GUID are
  retained byte-identical; the split moved the sources without content changes — full
  records in `migration.json` and `docs/migration/modules/blockoutbrush-unity-editor.md`.
- Editor assembly: `Heretical.BlockoutBrush.Unity.Editor.CoreCLR`
  (`includePlatforms: ["Editor"]`).
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/BlockoutBrush.Unity.Editor/src/com.hereticalsolutions.blockoutbrush.unity.editor`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). No legacy
  Mono/netstandard editor profile is authored in this phase (the landed
  standalone-editor-package convention ships a single editor package per family).

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter alongside its runtime sibling:

- `HereticalSolutions.BlockoutBrush.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.Math` and `HereticalSolutions.MeshGeneration.Interfaces`
  `0.1.0-alpha.1`)
- `HereticalSolutions.BlockoutBrush.IO` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.MeshGeneration.IO` `0.1.0-alpha.1`)
- `HereticalSolutions.BlockoutBrush.IO.glTF` `0.1.0-alpha.1` (the GLB exporter the export
  menu registers; brings the transitive `SharpGLTF.Core`/`SharpGLTF.Toolkit` `1.0.7`)
- `HereticalSolutions.Math` `0.1.0-alpha.1` (compile-required by the editor assembly: the
  `Measurement.Measure(Brush)` return type `Bounds3` and the `.ToNumerics()`/`.ToUnity()`
  extension signatures)

and the UPM adapters `com.hereticalsolutions.blockoutbrush.unity.coreclr` (the runtime
sibling — its `Heretical.BlockoutBrush.Unity.CoreCLR` assembly is referenced by the editor
asmdef and consumed by 7 of the 11 bodies) and `com.hereticalsolutions.math.unity.coreclr`
(the `Heretical.Math.Unity.CoreCLR` conversions assembly the editor asmdef references
directly), both `0.1.0-alpha.1`; UPM resolves version dependencies only from a UPM registry
or an embedded package, so the consumer supplies them by Git URL or embed alongside this
package. The runtime sibling co-installs `com.hereticalsolutions.meshgeneration.unity.coreclr`
(and, through it, `com.hereticalsolutions.splines.unity.coreclr`) and
`com.hereticalsolutions.math.unity.coreclr` transitively.

The editor asmdef's `precompiledReferences` carry the project-provided DLLs
(`HereticalSolutions.BlockoutBrush.Interfaces.dll`, `HereticalSolutions.BlockoutBrush.dll`,
`HereticalSolutions.BlockoutBrush.IO.dll`, `HereticalSolutions.BlockoutBrush.IO.glTF.dll`,
`HereticalSolutions.Math.dll`); they resolve against the project-provided DLLs via the
generated ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` §9). The editor additionally references the
`Heretical.Math.Unity.CoreCLR` assembly and `Unity.Mathematics` — both compile-required
(control-compile proven; see the module dossier).

Full consumer setup (ReferencePath bridge, A/B control pattern):
`docs/migration/upm-distribution.md`; restructuring dossier:
`docs/migration/modules/blockoutbrush-unity-editor.md`.

## Contents

- `Editor/`: the settings window, shortcuts + shortcuts window, the export menu (registers
  all built-in exporters including the glTF binary exporter via `GlbExporter`), the issues
  window, the material-browser window, the outliner window, and the `CsgBackendService`
  (CSG backend selection).
- `Editor/SceneViewTools/`: the toolbar `BlockoutBrushOverlay`, the modal
  `BlockoutBrushToolMode` with its manipulation handles, and the `BrushDocument2DWindows`
  orthographic views.

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` §8).

## License

MIT. See `LICENSE.md`.