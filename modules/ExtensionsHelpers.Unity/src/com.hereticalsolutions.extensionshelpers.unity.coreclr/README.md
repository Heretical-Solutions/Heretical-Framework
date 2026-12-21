# com.hereticalsolutions.extensionshelpers.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework extensions/helpers family.

- Ported from `Assets/Scripts/Framework/Extensions and helpers.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (the single source file lands
  byte-identical; no migration transforms — see the module's `migration.json`).
- Runtime assembly: `Heretical.ExtensionsHelpers.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/ExtensionsHelpers.Unity/src/com.hereticalsolutions.extensionshelpers.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.extensionshelpers.unity` and must not be installed together with this one.

## Dependencies

This package declares **no package dependencies** and needs **no project-level NuGet
import**: its only references are `UnityEngine` (editor-provided) and the BCL
(`System.Numerics`, used fully qualified), so the Option-C ReferencePath bridge has
nothing to resolve for this adapter. No UPM dependencies, no vendored DLLs (owner rule
2026-12-12; `docs/migration/upm-distribution.md`).

The engine-independent half of the family (`HereticalSolutions.ExtensionsHelpers`) and
the numeric helpers (`HereticalSolutions.Math.Helpers`) are separate NuGet packages; this
adapter deliberately references neither (zero shared types — the Unity-facing conversions
here overlap the landed `Heretical.Math.Unity` adapter's domain but share no type or
namespace).

## Contents

- `Runtime/`: `MathHelpersUnity` — the Unity-coupled helper surface of the family:
  `DegreesToRadians`, `TargetAngle` (direction vector to heading degrees: up 0, right 90,
  down 180, left -90), `GetWorldPosition` (rotate a point offset around an origin), the
  axis/uniform `Vector3` builders, the `Vector2`/`Vector3` plane conversions, and the
  `UnityEngine` <-> `System.Numerics` vector conversions.
- `Tests/EditMode/`: synchronous EditMode tests covering the whole public surface.

## Tests

EditMode tests compile only when the consuming project lists the package under
`"testables"` in `Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.