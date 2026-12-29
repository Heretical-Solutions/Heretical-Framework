# HereticalSolutions.TextureGeneration.Interfaces

Engine-independent texture generation contracts for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.TextureGeneration.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Math` (`Color32`)
- License: MIT

Contains the texture contract surface: the `TextureData` interchange currency
(width, height, channel count 1-4, row-major byte pixel buffer, pixel
accessors) and the `ITextureFactory` contract for the procedural primitives —
solid color, checkerboard, seeded value noise, and linear/radial gradients.
The package is engine-agnostic by design: it carries no engine or rendering
types, so engine adapters (e.g. a rendering backend) consume `TextureData`
and adapt it to their native texture representation.

## Example

```csharp
using HereticalSolutions.Math;
using HereticalSolutions.TextureGeneration;

// TextureData is the single currency: geometry + channel count + row-major pixels.
TextureData texture = new TextureData(64, 64, 4);

texture.SetPixel(0, 0, new byte[] { 255, 0, 0, 255 });

byte[] pixel = texture.GetPixel(0, 0);
```

## Verification

The contracts package has no test project of its own; it is built, packed, and
consumed through the implementation module:

```sh
python3 eng/verify-module.py modules/TextureGeneration
```