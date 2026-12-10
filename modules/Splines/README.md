# HereticalSolutions.Splines

Engine-independent splines for Heretical Framework: 3D and 2D Bezier/Hermite splines with
arc-length parameterization, parallel-transport frames, closest-point queries, and
dependency-free primitive-float serialization.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.Splines.Interfaces` | The `ISpline`/`ISpline2D` contracts, the `ISplineFactory` contract, the `SplineNode` data carrier, the readonly `SplineSample`, the `ETangentMode` enum, and the `EPlane2D` enum. |
| `HereticalSolutions.Splines` | The `Spline` and `Spline2D` implementations, the static `SplineOps` operations, the `SplineFactory`, the `SplineSegmentEvaluator`, the adaptive `ArcLengthTable`, the `SplineFrameTable`, the `ClosestPointQuery`, and the BCL-only `Serialization/` DTOs and `SplineSerializer`. |
| `HereticalSolutions.Splines.DI` | `SplinesBinder`, an optional binder that registers `SplineFactory` as the `ISplineFactory` singleton. |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL. `HereticalSolutions.Splines.Interfaces` and
`HereticalSolutions.Splines` consume `HereticalSolutions.Math` for vector helpers and bounds;
`HereticalSolutions.Splines.DI` consumes the DI contracts.

## Example

```csharp
using System.Numerics;
using HereticalSolutions.Splines;

var factory = new SplineFactory();

var spline = factory.Create(
    new[]
    {
        new SplineNode { Position = Vector3.Zero },
        new SplineNode { Position = new Vector3(3f, 4f, 0f) }
    },
    closed: false);

float length = spline.Length;
SplineSample sample = spline.SampleAtNormalizedDistance(0.5f);
Vector3 nearest = spline.ClosestPoint(new Vector3(1f, 5f, 0f)).Position;
```

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Splines
```

Builds both target frameworks, runs the rehosted fixtures, inspects package/provenance, and
compiles isolated consumers with the exact declared closures (interfaces, implementation, and DI).

See the [module dossier](../../docs/migration/modules/splines.md).
