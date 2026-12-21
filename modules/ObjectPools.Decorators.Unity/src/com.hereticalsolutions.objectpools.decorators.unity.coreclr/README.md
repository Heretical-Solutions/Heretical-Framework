# com.hereticalsolutions.objectpools.decorators.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework object-pool decorator
stack.

- Ported from `Assets/Scripts/Framework/ObjectPoolsV2.Decorators.Unity/` at source
  pin `e095e8099479b0028f83e968934f43380af4cd0d` (all 6 sources carry the documented
  D-015 namespace strip; recorded with per-file hashes in `migration.json`). The
  source folder carries no asmdef at the pin — this package gives the adapter its
  dedicated CoreCLR assembly.
- Runtime assembly: `Heretical.ObjectPools.Decorators.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/ObjectPools.Decorators.Unity/src/com.hereticalsolutions.objectpools.decorators.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.objectpools.decorators.unity` and must not be installed
  together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve
its own dependencies. The consuming project installs the framework NuGet packages at
the project level first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.ObjectPools.Decorators` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Builders` `0.1.0-alpha.1` — required because the builder
  extensions access `builder.Context`, declared on the `ABuilder<TContext>` base in
  this assembly (verified empirically: without it the compiler emits CS0012/CS1061).

The asmdef references the framework DLLs by bare name through `precompiledReferences`;
they resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference.

## Contents

- `Runtime/`: `GameObjectDecoratorPool` and `GameObjectDecoratorLeasePool` (the
  plain/lease decorator bases over pooled GameObjects: transform arguments +
  activation on pop, deactivate + re-parent + reset on push),
  `GameObjectTransformApplier` (the shared transform logic), `TransformArguments`
  (parent/world/local position/rotation pop arguments), and
  `Builders/UnityDecoratorPoolBuilder` + `Factories/UnityDecoratorPoolFactory` (the
  composition surface: `builder.DecoratedWithUnityPool(factory, poolParent)`).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they
compile only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.