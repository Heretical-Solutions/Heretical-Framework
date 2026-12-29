# HereticalSolutions.TextureGeneration

Engine-independent procedural texture generation for the Heretical Framework:
build checkerboards, solid colors, deterministic value noise, and gradients
that travel as the `TextureData` interchange currency — no engine types
anywhere in the pipeline. Mirrors the MeshGeneration suite shape: a
`TextureFactory` facade over the primitive generators, producing the shared
data currency.

## Package

| Package ID | Contents |
|---|---|
| `HereticalSolutions.TextureGeneration` | The `TextureFactory` facade (`ITextureFactory`) and the primitive generators (`TexturePrimitives`: `Solid`, `Checker`, `ValueNoise`, `LinearGradient`, `RadialGradient`). |

The package targets `net10.0`, is MIT-licensed, and depends only on other
Heretical Framework packages and the BCL:
`HereticalSolutions.TextureGeneration.Interfaces` (the `TextureData` /
`ITextureFactory` contracts) and `HereticalSolutions.Math` (`Color32`).

## Example

```csharp
using HereticalSolutions.Math;
using HereticalSolutions.TextureGeneration;

ITextureFactory factory = new TextureFactory();

// A 1x1 solid color (the rendering module's showcase currency).
TextureData solid = factory.CreateSolid(new Color32(200, 30, 30, 255));

// An 8x8 checkerboard with 4 cells per side.
TextureData checker = factory.CreateChecker(
    8, 4, Color32.White, new Color32(20, 20, 20, 255));

// Deterministic value noise: the same seed always yields the same pixels.
TextureData noise = factory.CreateValueNoise(256, seed: 1234, cells: 8);

// Gradients, horizontal or vertical, and radial from a normalized center.
TextureData gradient = factory.CreateLinearGradient(
    64, Color32.Black, Color32.White, vertical: false);
```

## Behavior

- **One currency** — every generator produces `TextureData` (width, height,
  channel count, row-major byte pixels); the primitives emit 4-channel RGBA,
  while `TextureData` itself supports 1-4 channels for custom data.
- **Deterministic noise** — value noise is a seeded integer-hash lattice
  interpolated with smoothstep; the same size, seed, and cell count always
  produce identical pixels, and different seeds diverge. No RNG state, no
  external dependency.
- **Exact endpoints** — gradients interpolate each channel from start to end;
  the t = 0 and t = 1 endpoints are exact, and single-pixel gradients fall
  back to the start color.
- **Checker parity** — cell size is max(1, size / cells); a cell is color A
  when the sum of its column and row indices is even, color B otherwise (the
  rendering module's checker algorithm, ported with byte colors instead of
  float vectors).
- **Validated arguments** — non-positive sizes, sub-1 cell counts, and
  non-positive radial radii throw `ArgumentException` at generation time.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/TextureGeneration
```

Builds both packages, runs the module test suite (texture data contracts,
primitive patterns, and factory delegation), inspects package/provenance, and
compiles consumers against the exact declared closures (contracts-only and
full implementation).