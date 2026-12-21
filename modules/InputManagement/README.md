# HereticalSolutions.InputManagement

Engine-independent input-management core for the Heretical Framework: the input manager
(backend lifecycle, device registry, per-frame event drain into typed source stores, normalized
clock), the compiled binding graph (activation sets, composites, processors), the interaction
evaluators (press/release/hold/tap/double-tap/chord/sequence/continuous), the context stack,
profile service and presets, live rebinding, and optional threaded polling.

## Package

- Package ID: `HereticalSolutions.InputManagement`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.InputManagement.Interfaces` (first-party contracts)
- License: MIT (first-party code)

Contains the source `Input managementV2` folder (30 `.cs` files at the pinned revision):
`Binding/` (the compiled graph: `BindingGraphCompiler`, `ResolvedSource`, `SourcePath`,
`RuntimeAction`, `RuntimeActivationSet`, `RuntimeComposite`, `RuntimeRequirement`,
`InputValueCoercion`), `Contexts/` (`InputContextStack` plus the manager's context partial),
`Devices/` (`DeviceRegistry`, `InputDeviceState`), `Evaluation/` (`ActionEvaluator`), `Events/`
(`ConcurrentEventQueue`, `InputEventBuffer`), `Interactions/` (the eight interaction
evaluator implementations), `Manager/` (`InputManager` partials and `InputThreadRunner`),
`Processors/` (deadzone/sensitivity/invert/normalize), `Profiles/` (`ProfileService`,
`InputProfilePresets`), and `Rebinding/` (`RebindingOperation`). It does not contain the Unity
backend, the samples, the debug UI, the V1 `Input management` family (excluded per D-007),
`.meta` sidecars, or the source process documents (`PLAN.md`, `PROGRESS.md`).

The source type `InputManagerV2` carried a generation suffix; per D-015 the landed type is
`InputManager` (file names `InputManager.cs`, `InputManager_Actions.cs`,
`InputManager_Contexts.cs`; original identifiers remain only in `sourcePath`/provenance — see
the dossier). Shipped `///` documentation and runtime messages carry no migration/generation
vocabulary (D-049).

## Example

```csharp
using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.DTOs;

var manager = new InputManager();
manager.RegisterBackend(myBackend); // any IInputBackend, e.g. the Silk backend

var profile = new InputProfileDTO { ProfileId = "default" };
profile.Actions.Add(new InputActionDTO("Jump", EInputValueKind.Button)
{
    Sets =
    {
        ActivationSetDTO.Of(RequirementDTO.Of("Gamepad.ButtonA", EInputInteraction.Press)),
    },
});
manager.LoadProfile(profile);

int jump = manager.GetActionHandle("Jump");
manager.Subscribe(e => { if (e.Phase == EActionPhase.Started) { /* ... */ } });

// Each frame:
manager.Update(1f / 60f);
if (manager.IsActionActive(jump)) { /* ... */ }
```

## Tests

The source `Input managementV2.Tests` folder (16 `.cs` files at the pinned revision: 14
fixtures + 2 fakes) is re-hosted under `tests/` and lands as
`HereticalSolutions.InputManagement.Tests` — 59 `[Test]` methods covering coercion, context
gating, end-to-end evaluation, hot-plug/multi-backend, mixed-interaction composition,
multi-device bindings, profile round-trips, rebinding, set-evaluator isolation, threaded
polling, the zero-allocation gate, and the interaction matrices (cross-source, edge, timed).
The fakes (`FakeInputBackend`, `FakeInputDevice`) land beside the fixtures. The source
`InputManagementV2.Tests.asmdef` and the `PROGRESS.md` process document are excluded.

## Scope

This package is the engine-free core of the InputManagement family (D-026/D-027); the contracts
live in `HereticalSolutions.InputManagement.Interfaces` and the SDL backend in
`HereticalSolutions.InputManagement.Silk`. There is no DI binder in the source family
(D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/InputManagement
```

Builds the package on `net10.0`, runs the re-hosted source tests (59 tests) plus the
consumer case, inspects package/provenance, and verifies the import hashes against the pinned
source revision.

See the [module dossier](../../docs/migration/modules/inputmanagement.md).