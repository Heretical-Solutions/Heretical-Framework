# com.hereticalsolutions.blockoutbrush.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework blockout-brush tool (runtime half).

- Ported from `Assets/Scripts/Framework/BlockoutBrush.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (5 runtime sources). All 5 `.cs.meta`
  GUIDs are retained byte-identical; 1 source is byte-identical (`BrushMeshBuilder.cs`);
  4 carry the recorded D-049 consumer-facing `///` doc rewrites only (zero code
  lines changed) — full records in `migration.json`. The editor half (11 sources from
  `Assets/Scripts/Framework/BlockoutBrush.Unity.Editor/`, originally landed under PR
  #245 in this package) was split into the sibling package
  `com.hereticalsolutions.blockoutbrush.unity.editor` on 2026-12-21
  (owner-authorized module-boundary restructuring) — see
  `docs/migration/modules/blockoutbrush-unity-editor.md`.
- Runtime assembly: `Heretical.BlockoutBrush.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/BlockoutBrush.Unity/src/com.hereticalsolutions.blockoutbrush.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.blockoutbrush.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.BlockoutBrush.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.BlockoutBrush` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.Math` and `HereticalSolutions.MeshGeneration.Interfaces`
  `0.1.0-alpha.1`)
- `HereticalSolutions.BlockoutBrush.IO` `0.1.0-alpha.1` (brings the transitive
  `HereticalSolutions.MeshGeneration.IO` `0.1.0-alpha.1`)
- `HereticalSolutions.MeshGeneration.Interfaces` `0.1.0-alpha.1` (explicit; also
  transitive via `HereticalSolutions.BlockoutBrush`)

(`HereticalSolutions.BlockoutBrush.IO.glTF` — the GLB exporter the export menu registers —
and `HereticalSolutions.Math` as a compile-required reference are editor-side and moved to
the sibling editor package on 2026-12-21; the runtime bodies reach no `HereticalSolutions.Math`
type directly and reference no glTF assembly.)

and the UPM adapter `com.hereticalsolutions.meshgeneration.unity.coreclr` (`0.1.0-alpha.1`) —
this package declares it in its `dependencies` per the landed MeshGeneration.Unity/Splines.Unity
co-install pattern; UPM resolves version dependencies only from a UPM registry or an embedded
package, so the consumer supplies it by Git URL or embed alongside this package. The
mesh-generation adapter co-installs `com.hereticalsolutions.splines.unity.coreclr` and
`com.hereticalsolutions.math.unity.coreclr` transitively. (The `com.hereticalsolutions.math.unity.coreclr`
co-install was editor-only — the editor asmdef references `Heretical.Math.Unity.CoreCLR`
directly and the runtime bodies bind none of its extension group — and moved to the sibling
editor package on 2026-12-21.)

The runtime asmdef's `precompiledReferences` carry the project-provided DLLs
(`HereticalSolutions.BlockoutBrush.Interfaces.dll`, `HereticalSolutions.BlockoutBrush.dll`,
`HereticalSolutions.BlockoutBrush.IO.dll`, `HereticalSolutions.MeshGeneration.Interfaces.dll`);
they resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` §9). The editor
asmdef (now in the sibling package) carries the glTF + Math DLLs and the
`Heretical.Math.Unity.CoreCLR`/`Unity.Mathematics` references — see the sibling package's
README and dossier.

Full consumer setup (ReferencePath bridge, A/B control pattern):
`docs/migration/upm-distribution.md`; module dossier:
`docs/migration/modules/blockoutbrush-unity.md`; editor-split dossier:
`docs/migration/modules/blockoutbrush-unity-editor.md`.