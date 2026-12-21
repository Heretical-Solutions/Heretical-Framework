# HereticalSolutions.MSDF.Baking.MsdfSharp

Engine-independent MSDF atlas baking backend for the Heretical Framework: it implements the
landed `IAtlasBaker` baking contracts (`HereticalSolutions.MSDF.Interfaces`) and turns a font
file plus a resolved charset into an RGBA8 multi-channel signed-distance-field (MSDF) atlas and
immutable runtime font data (`MSDFFontData`), with bake-integrity hashing, deterministic edge
coloring, auto-fitting square atlas packing, and astral-safe capped kerning extraction.

## Package

- Package ID: `HereticalSolutions.MSDF.Baking.MsdfSharp`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.MSDF.Interfaces` and `HereticalSolutions.MSDF`
  (first-party contracts and core), `MSDF-Sharp.Core` `[1.0.2]` (msdfgen geometry/generation,
  MIT), `FreeTypeSharp` `[3.0.1]` (FreeType binding + platform natives via package `runtimes`
  assets, MIT binding; the bundled FreeType native is distributed under the FreeType License —
  product election recorded in the module dossier)
- License: MIT (first-party code); third-party notices travel with the package

The baking pipeline: FreeType loads the font from bytes; glyph geometry loads per codepoint; the
tight packer places glyph boxes into a square atlas, auto-fitting from `InitialAtlasSize` by
doubling the side until the charset packs, capped at `MaxAtlasSize`; every glyph shape receives
deterministic edge coloring (`EdgeColoringSimple`, configured by `AngleThreshold` and
`EdgeColoringSeed`); per-glyph MSDF distance fields generate in parallel; the float atlas converts
to row-major RGBA8 pixels (alpha forced to opaque); font metrics, glyph entries (em-space plane
bounds, normalized atlas UVs, visuals flag), and kerning pairs (capped per glyph, largest
magnitude kept) flow into `MSDFFontBuilder`; the bake hash covers the font bytes, the requested
codepoints, and the bake-relevant settings.

Knobs the baking contract does not expose are fixed at the upstream pipeline defaults: miter
limit 1.0, overlapping-contour support on, automatic distance error correction with distance
checks at edges, no scanline pass, zero inner pixel padding, no vertical flip, and the font name
taken from the font file name without extension. `Bake` never throws for user-facing failures
(missing/corrupt font, invalid settings, packing failure, cancellation) — it returns a failed
`AtlasBakeReport` with a descriptive error and a null result; a null settings argument throws
`ArgumentNullException`. Cancellation is honored at stage boundaries and inside the glyph/kerning
loops; the generation stage runs to completion once started. `GetSupportedCodepoints` enumerates
the font's raw character map (unfiltered) and returns an empty set — never an exception — when the
font or native library is unavailable.

## Example

```csharp
using HereticalSolutions.MSDF;
using HereticalSolutions.MSDF.Baking.MsdfSharp;

var baker = new MsdfSharpAtlasBaker();

// Resolve the charset first (landed core presets, or the font's own map):
uint[] codepoints = CharsetPresets.Combine("é", CharsetPresets.AsciiPrintable);

var report = baker.Bake(new AtlasBakeSettings
{
    FontFilePath = "/path/to/DejaVuSans.ttf",
    FontSize = 32,
    PxRange = 4f,
    InitialAtlasSize = 256,
    MaxAtlasSize = 2048,
    Spacing = 1,
    OuterPadding = 1,
    Codepoints = codepoints,
    MaxKerningPairsPerGlyph = 16
}, out AtlasBakeResult result);

if (!report.Success)
{
    Console.Error.WriteLine(report.Error);
    return;
}

// result.TexturePixels: RGBA8 row-major pixels (Width x Height, alpha opaque)
// result.FontData: immutable MSDFFontData (glyph entries, metrics, kerning)
// result.BakeHash: sha256 over font bytes + codepoints + settings
IReadOnlyMSDFFont font = result.FontData;
```

## Tests

`modules/MSDF.Baking.MsdfSharp/tests/HereticalSolutions.MSDF.Baking.MsdfSharp.Tests` — NUnit,
`net10.0`. Validation/failure-path tests run everywhere; the end-to-end baking tests locate a
system font (override with the `MSDF_BAKING_TEST_FONT` environment variable) and report as
ignored on font-less hosts, so the suite stays green wherever no font exists while exercising the
full pipeline (native loading, packing, edge coloring, generation, pixel extraction, font data,
kerning caps, determinism, progress, cancellation) wherever a font exists.

## Scope notes

This package is the engine-independent baking backend. Unity-only surfaces of the source
implementation (the editor atlas-builder window and native preload, the `ScriptableObject` font
asset, the Unity text/layout/input runtime components, and the demo scene builder) are out of
scope here and remain deferred UPM/Unity candidates; see the module dossier
(`docs/migration/modules/msdf-baking.md`) for the full record, including the third-party route
(NuGet `MSDF-Sharp.Core` + `FreeTypeSharp`, with the pinned `MsdfAtlasGen`/`FontLoader` sources
vendored because their only NuGet distribution drags the forbidden `MSDF-Sharp.Extensions` /
ImageSharp closure) and the FreeType License election for the bundled native.