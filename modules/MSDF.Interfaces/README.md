# HereticalSolutions.MSDF.Interfaces

Engine-independent contracts for Heretical Framework MSDF text rendering.

## Package

- Package ID: `HereticalSolutions.MSDF.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none (BCL only)
- License: MIT

Contains the MSDF contract surface: the atlas-baking contracts (`IAtlasBaker`,
`AtlasBakeSettings`, `AtlasBakeReport`, `AtlasBakeResult`), the read-only baked font view
(`IReadOnlyMSDFFont`) with its glyph data (`GlyphEntry`, `GlyphRect`), the text-layout
contracts (`ITextLayouter`, `ITextGlyphSink`, `TextLayoutSettings`, `TextLayoutResult`,
`TextSpan`, `GlyphQuad`, `PositionedGlyph`, `ISpriteAtlas`/`SpriteEntry`, and the layout
enums `EFontStyle`, `HorizontalAlign`, `VerticalAnchor`, `OverflowMode`,
`MissingGlyphPolicy`), the rich-text parsing contracts (`IRichTextParser`, `IFontResolver`),
and the mesh-emission contracts (`ITextMeshBuilder`, `ITextMeshWriter`,
`TextMeshWriterExtensions`, `GlyphColor`, `MeshBucketKeys`). It does not contain the
layouter/parser/mesh-builder implementations, the baking implementation or its MsdfSharp
third-party dependency, the editor tooling, the Unity/ImGui adapters, `.meta` files,
asmdefs, or the discarded `Core` assembly.

## Example

```csharp
using HereticalSolutions.MSDF;

// `layouter` and `font` come from the MSDF implementation package.
TextLayoutSettings settings = TextLayoutSettings.Default;
settings.MaxLineWidth = 480f;
settings.Horizontal = HorizontalAlign.Center;

TextLayoutResult result = layouter.Layout(
    "Hello, msdf world",
    font,
    32f,
    settings,
    sink);
```

## Scope

This package is the contracts boundary of the MSDF family (D-026/D-027): the source
contracts folder is imported as its own module. The target namespace and package identifiers
drop the source generation suffix per the product generation-suffix policy; original identifiers
remain only in `sourcePath`/provenance (see the dossier). The MSDF core implementation, the
MsdfSharp baking adapter (a separate future assignment with its own third-party license
review), the editor tooling, the implementation test suite, and the Unity/ImGui adapters are
separate migration candidates; the superseded predecessor family is excluded per D-007. There
is no DI binder in the source contracts (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/MSDF.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests, inspects package/provenance, and
compiles an interface-only consumer with the exact declared closure (the package itself).

See the [module dossier](../../docs/migration/modules/msdf-interfaces.md).