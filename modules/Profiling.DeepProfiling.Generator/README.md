# Profiling.DeepProfiling.Generator

Engine-independent `net10.0` Roslyn source generator for the DeepProfiling
attribute convention. `DeepProfileGenerator` is a legacy `ISourceGenerator`
that emits profiling wrapper partial-method implementations for classes and
methods marked with `[DeepProfile]`, at compile time — no runtime weaving and
no reflection.

## Package shape (analyzer package)

The package `HereticalSolutions.Profiling.DeepProfiling.Generator` is an
**analyzer-only NuGet package**: the generator DLL is packed into
`analyzers/dotnet/cs/`, so a consumer auto-wires it into `csc` with a plain
`PackageReference` and gets no library reference at all:

```xml
<PackageReference Include="HereticalSolutions.Profiling.DeepProfiling.Generator" Version="0.1.0-alpha.1" />
```

The only dependency — `Microsoft.CodeAnalysis.CSharp` (centrally pinned
`[5.3.0]`) — is declared `PrivateAssets="all"`: it is a build-time reference
for the generator itself and never flows to consumers (the compiler host
supplies Roslyn). The nuspec dependency group is therefore empty and the
consumer closure is exactly this package.

## The attribute convention

The generator matches the attributes by **short name** (`DeepProfile`,
`DeepProfileExclude`) and carries no reference to the contracts package; the
canonical contracts (`DeepProfileAttribute` with an optional `Category`, and
`DeepProfileExcludeAttribute`) live in
`HereticalSolutions.Profiling.Interfaces` under the namespace
`HereticalSolutions.Profiling.DeepProfiling`.

A source generator can only add source, not rewrite a body, so
instrumentation uses partial methods: declare the entry point as a bodyless
`partial` method, and write the implementation in a paired `..._Body` method.

```csharp
[DeepProfile(Category = "Physics")]
public partial class PhysicsEngine
{
    public partial void Simulate(float dt);      // the generator supplies this

    private void Simulate_Body(float dt)         // you supply this
    {
        // ...
    }
}
```

On a class, every bodyless `partial` method gets a wrapper; on a single
method, only that method does. `[DeepProfileExclude]` skips a method inside a
marked class (an excluded method must supply its own entry point, because the
generator will not). The category resolution order is: method attribute →
class attribute → containing namespace.

## Generated-code contract

The emitted wrapper reads
`global::HereticalSolutions.Profiling.DeepProfiling.DeepProfileRuntime.Session`
and, when a session is enabled, opens
`DeepProfileRuntime.BeginScope("<Type>.<Method>", "<category>")` around the
`..._Body` call. Those members are provided by the DeepProfiling runtime
package (a separate package of the same family); a project that uses the
generated wrappers must reference that runtime.

## Diagnostics

- `DPROF001` (warning): a method marked `[DeepProfile]` is not declared
  `partial`, so it cannot be instrumented.
- `DPROF002` (warning): a class marked `[DeepProfile]` is not declared
  `partial`, so none of its methods were instrumented.

Both are enabled by default under the category
`HereticalSolutions.Profiling.DeepProfiling`.

## Known limitations (carried source behavior)

These are disclosed source-generator limitations, carried as-is; fixing any
of them changes generated code and requires a separate decision:

- `[DeepProfile]` on a **generic class** (`Foo<T>`) or a **nested class**
  cannot compile: the emitted part is `partial class Foo` (arity and nesting
  are not modelled), and the marker name loses the outer scope for nested
  types.
- The emitted wrapper part is always `public partial`, regardless of the
  declared method accessibility; a `private`/`internal`/`protected` partial
  declaration yields a mismatched part.
- For **void** methods the body call is emitted only inside the enabled
  branch: with no session or a disabled session the instrumented void method
  is a no-op. Non-void methods still return the body's result when disabled.
- For a class in the **global namespace** without an explicit category, the
  category fallback emits the literal `<global namespace>` as the marker
  category (cosmetic carried behaviour).

## Host pairing

The generator targets `net10.0` against Roslyn `[5.3.0]` (the accepted
Codegen-module election). It cannot load in the source Unity 6 project
(Roslyn 4.3.1); the source repository's `Tools/Tracy/build-deep-profile-generator.sh`
and its `Assets/Plugins/Analyzers` install path are therefore not carried.
Unity 7 CoreCLR consumption of the analyzer package is a separate, pending
verification.

## Provenance

`migration.json` in this folder records the source revision, per-file hashes,
migration changes, exclusions, and the pending sequence items; the module
dossier is `docs/migration/modules/profiling-deepprofiling-generator.md`.