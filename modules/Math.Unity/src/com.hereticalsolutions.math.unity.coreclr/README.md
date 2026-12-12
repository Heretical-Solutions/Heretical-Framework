# com.hereticalsolutions.math.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework math stack.

- Ported from `Assets/Scripts/Framework/Math.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (conversion logic byte-identical;
  consumer-facing XML documentation added to every public member).
- Runtime assembly: `Heretical.Math.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Math.Unity/src/com.hereticalsolutions.math.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.math.unity` and must not be installed together with this one.

## Dependencies and provenance

This package depends on `com.hereticalsolutions.dependencies.math` `0.1.0-alpha.1`, an exact
build-time projection of the framework NuGet package `HereticalSolutions.Math` `0.1.0-alpha.1`
(`net10.0` asset, BCL-only). The projected package carries the original `.nuspec`, `LICENSE`,
`README.md`, and a `provenance.json` with the NuGet package SHA-256 and per-file hashes.

The projection is produced by the framework's `eng/pack-unity-dependencies.py` tooling from the
exact local `.nupkg` and the reviewed lock `eng/unity-registry/math-dependencies.lock.json`; the
framework repository never commits generated payloads. Because Unity resolves a `package.json`
dependency only from a UPM registry or an embedded package, a consumer that Git-installs this
adapter must also provide `com.hereticalsolutions.dependencies.math` as an embedded package
(`Packages/com.hereticalsolutions.dependencies.math/`) projected from that lock. See the
development repository's UPM distribution documentation for the exact command sequence.

`Unity.Mathematics` is provided by the Unity 7 editor as a built-in package; it is referenced
by assembly name in the assembly definition and is not declared as a package dependency.

## Conversions

The package converts between:

- `System.Numerics` types (`Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Matrix4x4`) and the
  framework math primitives (`Bounds3`, `Color32`) on one side, and
- `UnityEngine` types (`Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Matrix4x4`, `Bounds`,
  `Color32`) on the other (`UnityConversions`);
- `System.Numerics` types and `Unity.Mathematics` types (`float2`, `float3`, `float4`,
  `quaternion`) (`MathematicsConversions`).

All conversions are exact component copies; no value is rescaled, normalized, or otherwise
altered. The one arithmetic-bearing conversion is `UnityEngine.Bounds` ↔ `Bounds3`, which maps
through the bounds center and extents (or center and full size); see the method docs.

### Matrix4x4 convention

`UnityEngine.Matrix4x4` is row-major with translation in `m03`/`m13`/`m23`;
`System.Numerics.Matrix4x4` uses the transposed convention with translation in
`M41`/`M42`/`M43`. `UnityConversions` handles the transpose explicitly in both directions.

## Tests

EditMode tests (`Tests/EditMode`) verify both conversion directions, the matrix transpose
convention, the bounds center/extents mapping (with explicit tolerance where float32 arithmetic
can drift by an ULP), and exact round-trips for colors and vector/quaternion components. The
tests are fully synchronous. A Git- or registry-installed package's EditMode tests compile only
when the consuming project lists the package under `"testables"` in `Packages/manifest.json`.

## License

MIT. See `LICENSE.md`.
