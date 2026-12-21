# com.hereticalsolutions.physics.jolt.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework Jolt physics stack.

- Ported from `Assets/Scripts/Framework/Physics.Jolt.Unity/` at source pin
  `e095e8099479b0028f83e968934f43380af4cd0d` (all 10 sources byte-identical).
- Extended on 2026-12-18 (owner decision "Extend now") with the additional surface of the
  Unity 7 alpha wrapper's standalone Jolt integration (`Assets/Jolt/` at
  `91223f4158f69f11001a92fba56dbf6bd12a8411`): the constraint joint family, the virtual
  character controller and its optional keyboard driver, the sensor contact reporter, and a
  Unity-facing query facade. The extension is additive; the originally ported surface is
  unchanged. See the module dossier
  (`docs/migration/modules/physics-jolt-unity.md`) for the per-file adaptation record.
- Runtime assembly: `Heretical.Physics.Jolt.Unity.CoreCLR`; editor assembly:
  `Heretical.Physics.Jolt.Unity.Editor.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Physics.Jolt.Unity/src/com.hereticalsolutions.physics.jolt.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.physics.jolt.unity` and must not be installed together with this one.

## Dependencies (Option C)

This package declares **no NuGet-backed dependencies**: a UPM package cannot resolve its own
dependencies. The consuming project installs the framework NuGet packages at the project level
first (native MSBuild NuGet), then this adapter:

- `HereticalSolutions.Physics.Jolt.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Physics.Jolt.Primitives` `0.1.0-alpha.1`
- `HereticalSolutions.Physics.Jolt.Queries` `0.1.0-alpha.1`
- `HereticalSolutions.Logging.Interfaces` `0.1.0-alpha.1`
- `JoltPhysicsSharp` `2.21.0` (brings the transitive `JoltPhysics.Native` native `joltc` assets)

and installs the UPM runtime adapter

- `com.hereticalsolutions.logging.unity.coreclr` `0.1.0-alpha.1` — the Unity debug logger
  factory (`LoggerFactoryUnity`) the scene host builds its logger with. This package declares
  it in its `dependencies`; UPM resolves version dependencies only from a UPM registry or an
  embedded package, so the consumer supplies it by Git URL or embeds it alongside this package.

The asmdefs reference the framework/third-party DLLs by bare name through
`precompiledReferences`; they resolve against the project-provided DLLs via the generated
ReferencePath bridge (`eng/unity-nuget-reference-path.py`,
`docs/migration/upm-distribution.md` section 9). `UnityEngine`/`UnityEditor` are provided by
the editor and need no reference.

## Contents

- `Runtime/`: `JoltPhysicsScene` (the simulation host: initialize/auto-step/manual-step,
  serialized simulation settings, layer configuration), `JoltRigidBodyComponent`,
  `JoltColliderComponent` (shape factory, shape-data contract, gizmo hook),
  `JoltTriggerComponent` (overlap-driven UnityEvents),
  `JoltLayerConfigurationScriptableObject`, `JoltConversionHelpers`
  (Unity <-> System.Numerics), and `JoltGizmoDrawer`.
  The joint family: the `JoltJoint` realization base with `JoltDoFMode` (`JoltJoints.cs`)
  and the nine constraint components `JoltPointJoint`, `JoltFixedJoint`, `JoltHingeJoint`,
  `JoltSliderJoint`, `JoltConeJoint`, `JoltDistanceJoint`, `JoltGearJoint`, `JoltSixDoFJoint`,
  and `JoltSwingTwistJoint`, each binding two `JoltRigidBodyComponent`s through the scene's
  physics system. `JoltCharacterController` (the virtual character: capsule, slopes, stairs,
  jump, gravity; drive it with `Move`/`Jump`/`Teleport`), `JoltCharacterDriver` (an optional
  keyboard driver over the legacy input manager), `JoltSensorReporter` (main-thread contact
  polling with sensor enter/exit counting and `IJoltContactListener` dispatch), and
  `JoltSceneQueries` (a Unity-facing facade over the engine-independent
  `HereticalSolutions.Physics.Jolt.Queries` surface: ray casts, sphere/box/capsule sweeps,
  point and sphere overlaps).
- `Editor/`: `JoltColliderComponentEditor` (inspector + scene handles), `JoltHandleDrawer`,
  and `JoltTestBoardWindow` (developer diagnostic over the raw `joltc` P/Invokes).

## Tests

The source folder carries no tests; none are authored. If tests are added later, they compile
only when the consuming project lists the package under `"testables"` in
`Packages/manifest.json` (`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.