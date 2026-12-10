# HereticalSolutions.Math

Engine-agnostic math primitives and `System.Numerics` helpers for Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Math`
- Package version: `0.1.0-alpha.1` (initial pre-release; not published by this module PR)
- Target frameworks: `net10.0`
- Runtime third-party dependencies: none
- License: MIT

The package contains `Bounds3`, `Color32`, and `NumericsHelpers`. It does not contain Unity assemblies, `.meta` files, asmdefs, or the old `Core` assembly. Unity conversions belong to a later Math.Unity UPM scope.

## Helper package

`HereticalSolutions.Math.Helpers` is the domain-general numeric helper package for Heretical Framework. It carries the generic `Clamp<T>` extension (a `CompareTo`-based clamp into an inclusive range) and two explicitly named tolerances, both in seconds with documented comparison semantics:

- `TimerDurationZeroThresholdSeconds` — a duration strictly below this is treated as zero length, so progress is reported as zero instead of divided by it.
- `TimeUpdateMagnitudeThresholdSeconds` — a delta whose absolute magnitude is strictly below this is treated as insignificant and skipped.

The two thresholds are deliberately separate named constants rather than one shared `EPSILON`, so each can change independently for its own purpose. The package is BCL-only with no first-party dependencies.


## Example

```csharp
using System.Numerics;
using HereticalSolutions.Math;

var bounds = Bounds3.Empty();
bounds.Encapsulate(Vector3.Zero);
bounds.Encapsulate(Vector3.One);

Vector3 direction = NumericsHelpers.SafeNormalize(
    new Vector3(3f, 0f, 4f),
    Vector3.UnitY);
```

The package is built locally during module validation. Its GitHub Packages publication is a separate release decision; do not add a package reference until a version has actually been published.

## Verification

Run from the product repository root:

```sh
eng/verify-math.sh
```

The script restores with committed lock files, builds both target frameworks, runs the plain .NET NUnit suite, packs the library, and tests a clean .NET 8 consumer from the produced local package.
