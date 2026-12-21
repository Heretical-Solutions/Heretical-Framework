# HereticalSolutions.Entities.Events

Event-world bus for the Heretical Framework entity runtime: events are
ephemeral entities in a dedicated Arch world, drained and dispatched per frame
with handler exception isolation. The package lands the source
`EntitiesV2.Events` folder as the standalone package
`HereticalSolutions.Entities.Events` — its body consumes no first-party types;
cross-entity addressing inside payload types uses the already-landed
`HereticalSolutions.Entities.Interfaces` `EntityRef`, never raw ids.

## Package

- `HereticalSolutions.Entities.Events`: four source types —
  `EventTag<TPayload>` (marker tag component identifying an event entity),
  `IEventHandler<TPayload>` (handler contract; throwing is isolated by the
  dispatcher), `EventBus` (emits typed payloads as ephemeral entities in a
  dedicated Arch world via parameterless create plus typed adds), and
  `EventDispatcher` (per-payload-type registration, drain-and-dispatch: query,
  copy, destroy, invoke — one failing handler does not abort the frame's
  remaining events; `OnHandlerError` exception hook). It depends only on
  `Arch` `[2.1.0]` (exact) at `0.1.0-alpha.1`.

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.Entities.V2.Events` becomes `HereticalSolutions.Entities.Events`
(D-015). `Arch` is the maintained upstream Arch ECS library
(<https://github.com/genaray/Arch>, Apache-2.0); the exact pin and its
transitive closure are recorded in the third-party notices and the module
dossier.

## Example

```csharp
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Events;

using Arch.Core;

public readonly struct DamageEvent
{
    public EntityRef Target;
    public int Amount;
}

sealed class Handler : IEventHandler<DamageEvent>
{
    public void Handle(in DamageEvent payload) { /* apply damage */ }
}

var bus = new EventBus(World.Create());
var dispatcher = new EventDispatcher(bus);
dispatcher.Register(new Handler());

bus.Emit(new DamageEvent { Target = targetRef, Amount = 25 });
dispatcher.DispatchAll(); // drain once per frame, first
```