# com.hereticalsolutions.inputmanagement.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework input-management stack.

- Ported from `Assets/Scripts/Framework/Input managementV2.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` with the D-015 generation-suffix strip
  (namespace `HereticalSolutions.InputManagement.V2.Unity` →
  `HereticalSolutions.InputManagement.Unity`; `UnityInputBackendV2` → `UnityInputBackend`;
  `UnityInputSystemBackendV2` → `UnityInputSystemBackend`; landed-core references retargeted to
  the unversioned landed API) and the D-049 generation-vocabulary cleanup in class docs and two
  log messages.
- Runtime assembly: `Heretical.InputManagement.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/InputManagement.Unity/src/com.hereticalsolutions.inputmanagement.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.inputmanagement.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.InputManagement.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.InputManagement` `0.1.0-alpha.1`
- `HereticalSolutions.InputManagement.Silk` `0.1.0-alpha.1` (brings its transitive
  `Silk.NET.SDL` closure)
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`

and installs the UPM runtime adapter

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Unity debug logger
  factory (`LoggerFactoryUnity`) the scene host builds its logger with. This package declares
  it in its `dependencies`; UPM resolves version dependencies only from a UPM registry or an
  embedded package, so the consumer supplies it by Git URL or embeds it alongside this package.

The asmdef references the framework DLLs by bare name through `precompiledReferences`; they
resolve against the project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py`, `docs/migration/upm-distribution.md` section 9).
`UnityEngine` is provided by the editor and needs no reference.

The new Input System backend (`UnityInputSystemBackend`) is guarded by
`#if ENABLE_INPUT_SYSTEM` and is dormant (compiles empty) unless the consuming project installs
`com.unity.inputsystem`; the source project carries no Input System package at the pin. The
authored asmdef deliberately does not reference `Unity.InputSystem` (declare-what-you-use);
see `docs/migration/modules/inputmanagement-unity.md` for the disclosed consumer-side
consideration.

## Contents

- `Runtime/Backend/`: `UnityInputBackend` (legacy-Input keyboard/mouse/touch logical devices
  over the timestamped event-drain contract), `UnityInputSystemBackend`
  (ENABLE_INPUT_SYSTEM-guarded new Input System backend), `UnityInputModeDetector`
  (legacy-vs-new detection with the runtime assembly probe), and `UnityInputBackendFactory`
  (backend selection with the legacy fallback).
- `Runtime/Host/`: `InputManagerHost` (MonoBehaviour scene host: manager ownership, frame
  pump, preset profile load, optional Silk SDL gamepad/sensor backend registration, clean
  teardown).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.