# com.hereticalsolutions.diligentscript.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework DiligentScript stack.

- Ported from `Assets/Scripts/Framework/DiligentScript.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (both sources byte-identical).
- Runtime assembly: `Heretical.DiligentScript.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/DiligentScript.Unity/src/com.hereticalsolutions.diligentscript.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.diligentscript.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.DiligentScript.VM` `0.1.0-alpha.1` — the stack machine, host, opcode
  table, host binder, and event surface (brings the transitive
  `HereticalSolutions.DiligentScript.Bytecode` `0.1.0-alpha.1` — the program/value data model
  and assembler — plus `HereticalSolutions.Logging.Interfaces` and
  `HereticalSolutions.Asynchronous` `0.1.0-alpha.1`)
- `HereticalSolutions.DiligentScript.Lang` `0.1.0-alpha.1` — the DiligentLang front-end
  compiler (brings the transitive VM/Bytecode packages and `Antlr4.Runtime.Standard`)

and installs the UPM runtime adapter

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the
  `LoggerFactoryUnity` host logger factory the behaviour uses. This package declares it in
  its `dependencies`; UPM resolves version dependencies only from a UPM registry or an
  embedded package, so the consumer supplies it by Git URL or embeds it alongside this
  package.

The asmdefs reference the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference.

## Contents

- `Runtime/`: `DiligentBindingsAsset` (the inspector-authorable sandbox whitelist: target
  MonoBehaviour, host events with payload arity, host variables with kind/value/read-only,
  and `[DiligentScriptCallable]` auto-bind; `Apply` populates a `DiligentHostBinder`) and
  `DiligentScriptHostBehaviour` (hosts one DiligentVM process on a GameObject: compiles a
  DiligentLang `.ds` TextAsset or assembles a `.dsbc` listing on Start, ticks the process
  every Update/FixedUpdate with a configurable instruction budget, surfaces faults through
  the framework logger and an `OnFault` event, and exposes `Binder`/`RaiseEvent` for runtime
  host bindings).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 6).

## License

MIT. See `LICENSE.md`.