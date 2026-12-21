# HereticalSolutions.InputManagement.Interfaces

Engine-independent contracts for the Heretical Framework input-management family: the backend
and device contracts, the tagged-union `InputValue` and `InputSourceEvent` carriers, the
interaction kinds/params/state/result, the context stack, the rebinding operation, the profile
DTO graph, and the action map — the contract surface the core and the backends bind to.

## Package

- Package ID: `HereticalSolutions.InputManagement.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only (`System`, `System.Numerics` for `Vector2`/`Vector3`)
- License: MIT (first-party code)

Contains the source `Input managementV2.Interfaces` folder (32 `.cs` files at the pinned
revision): `Actions/` (`ActionEvent`, `ActionState`, `IInputActionMap`), `Backends/`
(`IInputBackend`, `IDeferredDeviceChanges`), `Contexts/` (`IInputContextStack`), `Devices/`
(`IInputDevice`, `IHapticDevice`, `ILEDDevice`, `IAdaptiveTriggerDevice`, `DeviceMetadata`,
`DeviceCapabilities`), `DTOs/` (the profile/action/set/requirement/composite/processor/context
graph plus the `Processors/ProcessorDTO`), `Enums/` (device class flags, value kinds, action
phases, interaction kinds, composite kinds, connection states), `Interactions/`
(`IInputInteraction`, `InteractionParams`, `InteractionState`, `InteractionResult`),
`Rebinding/` (`IRebindingOperation`), and `Values/` (`InputValue`, `InputSourceEvent`). It does
not contain the Unity-facing integration, the samples, the debug UI, the V1 `Input management`
family (excluded per D-007), `.meta` sidecars, or the source process documents (`PLAN.md`,
`PROGRESS.md`).

The source namespace `HereticalSolutions.InputManagement.V2` carried a generation suffix; per
D-015 the landed namespaces are `HereticalSolutions.InputManagement` and
`HereticalSolutions.InputManagement.DTOs` (original identifiers remain only in
`sourcePath`/provenance — see the dossier).

## Example

```csharp
using System.Numerics;
using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.DTOs;

InputValue stick = InputValue.FromVector2(new Vector2(0.8f, 0f));

var profile = new InputProfileDTO { ProfileId = "default" };
profile.Actions.Add(new InputActionDTO("Fire", EInputValueKind.Button)
{
    Sets =
    {
        ActivationSetDTO.Of(RequirementDTO.Of("Gamepad.ButtonA", EInputInteraction.Press)),
    },
});

var action = profile.FindAction("Fire");
```

## Scope

This package is the contracts boundary of the InputManagement family (D-026/D-027): the source
interfaces folder is imported as its own top-level module, and the core
(`HereticalSolutions.InputManagement`) and the Silk backend
(`HereticalSolutions.InputManagement.Silk`) reference it. The package is contract-only — no
concrete implementation of any contract lives here (pinned by the authored contract-shape
tests). There is no DI binder in the source family (D-017 binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/InputManagement.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (36 tests: value/interaction/
DTO/device-enum/event behavior plus reflection contract-shape pins), inspects package/
provenance, verifies the import hashes against the pinned source revision, and runs the
clean-consumer case (the package closure is first-party-free: exactly this package).

See the [module dossier](../../docs/migration/modules/inputmanagement.md).