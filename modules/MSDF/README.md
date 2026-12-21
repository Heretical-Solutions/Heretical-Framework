# HereticalSolutions.MSDF

Engine-independent MSDF text core for the Heretical Framework: bake-integrity hashing, charset
construction (preset ranges, custom strings, surrogate decoding, control filtering), astral-safe
kerning-key composition, the mutable font builder producing immutable runtime font data, the
default text layouter (single measurement walk: wrap, alignment, vertical anchors, overflow
truncation/ellipsis, inline sprites, missing-glyph policies, tab stops), the default rich-text
parser (TMP-compatible tag subset), and the default text mesh builder (4 vertices + 6 indices per
glyph, int indices end to end).

## Package

- Package ID: `HereticalSolutions.MSDF`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.MSDF.Interfaces` (first-party contracts)
- License: MIT (first-party code)

Contains the source `MSDFV2` folder (9 `.cs` files at the pinned revision): `Baking/`
(`BakeHash`, `CharsetPresets`), `Font/` (`KerningKey`, `MSDFFontBuilder`, `MSDFFontData`),
`Layout/` (`EllipsisSplicer`, `RichTextParser`, `TextLayouter`), and `Meshing/`
(`TextMeshBuilder`). It does not contain the MsdfSharp baking adapter (a separate future
assignment with its own third-party license review), the editor tooling, the Unity/ImGui
adapters, the V1 `MSDF` family (excluded per D-007), `.meta` sidecars, asmdefs, or the family
process documents (`Assets/Scripts/Framework/Docs/MSDF redesign/`).

No source type, file, or package identifier other than the namespace segment carries a
generation suffix; per D-015 the namespace `HereticalSolutions.MSDF.V2` lands as
`HereticalSolutions.MSDF` (original identifiers remain only in `sourcePath`/provenance — see
the dossier). Shipped `///` documentation carries no migration/generation vocabulary (D-049);
the caller-facing design notes comparing against the superseded legacy implementation are
retained rationale, not migration vocabulary.

## Example

```csharp
using HereticalSolutions.MSDF;

// `font` is an IReadOnlyMSDFFont produced by MSDFFontBuilder (or loaded from a bake).
MSDFFontBuilder builder = new MSDFFontBuilder();
builder.FontName = "MyFont";
builder.DesignSize = 64f;
builder.AddGlyph(myGlyphEntry);
builder.AddKerning('A', 'V', -0.08f);
IReadOnlyMSDFFont font = builder.ToImmutable();

TextLayouter layouter = new TextLayouter();
TextLayoutSettings settings = TextLayoutSettings.Default;
settings.MaxLineWidth = 480f;
settings.Horizontal = HorizontalAlign.Center;

TextLayoutResult result = layouter.Layout("Hello, msdf world", font, 32f, settings, sink);

TextMeshBuilder meshBuilder = new TextMeshBuilder();
int vertexCount = meshBuilder.Build(positionedGlyphs, GlyphColor.White, writer);
```

## Tests

The source `MSDFV2.Tests` folder (6 `.cs` files at the pinned revision: 6 fixtures plus the
`StubFont`/`ListGlyphSink` helpers) is re-hosted under `tests/` and lands as
`HereticalSolutions.MSDF.Tests` — 42 `[Test]` methods covering font-data round-trips (including
astral codepoints and collision-free kerning keys), duplicate handling, layout (kerning, line
breaking, alignment, vertical anchors, truncation, ellipsis splicing, missing-glyph policies,
tabs), custom-emoji/PUA sprite resolution, inline sprites, rich-text parsing (colors, styles,
sizes, font/font resolver, sprites, malformed tags), and mesh building (vertex order/winding,
index integrity past the legacy ushort ceiling, color propagation). Fixture bodies are
preserved verbatim apart from the namespace strip. The source `MSDFV2.Tests.asmdef` (Editor-only
platform, precompiled `nunit.framework.dll` reference) is excluded.

## Scope

This package is the engine-free core of the MSDF family (D-026/D-027); the contracts live in
`HereticalSolutions.MSDF.Interfaces`. The MsdfSharp baking adapter, the editor tooling, and the
Unity/ImGui adapters are separate migration candidates. There is no DI binder in the source
family (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/MSDF
```

Builds the package on `net10.0`, runs the re-hosted source tests (42 tests) plus the consumer
case, inspects package/provenance, and verifies the import hashes against the pinned source
revision.

See the [module dossier](../../docs/migration/modules/msdf.md).