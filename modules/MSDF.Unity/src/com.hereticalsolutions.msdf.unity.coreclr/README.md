# com.hereticalsolutions.msdfv2.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework MSDF text stack — the
`MSDFV2.Unity` integration layer: the font/sprite-atlas ScriptableObject assets, the
world-space text component and its factory, the pooled mesh writer, the material caches,
and the shared material/shader resources.

- Ported from `Assets/Scripts/Framework/MSDFV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d`. All ten `.cs` files land **byte-identical**
  to the pin (namespace `HereticalSolutions.MSDF.V2.Unity` preserved as authored); the
  retained `.meta` files keep their pinned Unity-generated GUIDs.
- Runtime assembly: `Heretical.MSDFV2.Unity.CoreCLR`
  (rootNamespace `HereticalSolutions.MSDF.V2.Unity`).
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile). The
  legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.msdfv2.unity` and must not be installed together with this one.

## Dependencies and provenance (Option-C native-NuGet recipe)

This package declares **no** UPM `dependencies` and vendors **no** DLLs. The consuming
project provides the framework contracts at the project level first, then installs this
adapter, and the assembly definition's `precompiledReferences` resolve against the
project-provided DLLs through the generated `ReferencePath` bridge. See
`docs/migration/upm-distribution.md` §9 and decision D-105.

Required project-level NuGet packages (installed by the consuming project before this
adapter):

- `HereticalSolutions.MSDF.Interfaces` `0.1.0-alpha.1` (`net10.0`) — supplies `GlyphEntry`,
  `GlyphRect`, `SpriteEntry`, `IReadOnlyMSDFFont`, `ISpriteAtlas`, `PositionedGlyph`,
  `TextLayoutSettings`, `TextLayoutResult`, `ITextGlyphSink`, `ITextMeshWriter`.
- `HereticalSolutions.MSDF` `0.1.0-alpha.1` (`net10.0`) — supplies `MSDFFontData`,
  `TextLayouter`, `TextMeshBuilder`.

The assembly definition references these two DLLs by name
(`HereticalSolutions.MSDF.Interfaces.dll`, `HereticalSolutions.MSDF.dll`). After the
project-level restore, run the consuming project's `eng/unity-nuget-reference-path.py`
generator so the bridge emits the matching `ReferencePath` entries; Unity's asmdef
converter then resolves the bare references.

## Scope

The adapter ports the ten `MSDFV2.Unity` files:

- `ETextUpdateMode` — when the component rebuilds its mesh (on-change vs every frame).
- `GlyphEntryDTO` — Unity-serializable mirror of the readonly `GlyphEntry` core struct.
- `MSDFFontAsset` — ScriptableObject pairing the baked atlas texture with font metadata.
- `MSDFSpriteAtlasAsset` — sprite atlas ScriptableObject for inline icons (`ISpriteAtlas`).
- `MSDFTextComponent` — world-space MSDF text renderer (single owned mesh, property-block
  driven, dirty-flag invalidation).
- `MSDFTextFactory` — creation helpers for `MSDFTextComponent`.
- `MSDFTextResources` — shared default materials resolved from the MSDF shaders by name.
- `MeshTextMeshWriter` — `ITextMeshWriter` writing into pooled Unity arrays with submesh
  bucketing and faux bold/italic.
- `FontMaterialCache` / `SpriteMaterialCache` — per-font/per-atlas material instances.

## Shaders (excluded from this landing)

The source folder also carries two shader assets
(`Resources/HereticalSolutions_MSDFV2_Text.shader`,
`Resources/HereticalSolutions_MSDFV2_Sprite.shader`, found by `MSDFTextResources` via
`Shader.Find("HereticalSolutions/MSDFV2/Text")` / `…/Sprite`). They are **not landed** in
this package: the migration provenance tooling records only `.cs`/`.md` snapshots
(`eng/import-module.py`), and every landed UPM adapter is code-only. `MSDFTextResources`
degrades gracefully — the shared materials stay null and components render nothing until
the shaders exist. Landing the shader assets (with asset provenance) is a follow-up owner
decision; see `docs/migration/modules/msdfv2-unity.md`.

## Tests

EditMode tests are pending; a Git- or registry-installed package's EditMode tests compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json`, and they require the Unity editor to run.

## License

MIT. See `LICENSE.md`.