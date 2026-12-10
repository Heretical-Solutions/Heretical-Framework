# HereticalSolutions.FSM

Engine-independent finite state machines for Heretical Framework: engine-free contracts plus a
queue-driven implementation and an optional thread-safe decorator.

## Packages

| Package ID | Contents |
|---|---|
| `HereticalSolutions.FSM.Interfaces` | The state, transition, transition-request, transition-controller, and state-machine interfaces, plus the serializable `SStateDTO<TKey>`, `SStateMachineDTO<TKey>`, and `STransitionDTO<TKey>` DTOs, the `ETransitionOrder`/`ETransitionPhase`/`ETransitionState` enums, and the readonly `STransitionProgress` struct. |
| `HereticalSolutions.FSM` | The generic `BaseStateMachine<TKey, TBaseState>` (queued event transitions and immediate transitions, exit/enter ordering, hierarchical child machines, request pooling), the fluent `StateMachineBuilder<TKey, TBaseState>`, the `FSMFactory`, the `BasicTransitionController<TBaseState>`, the `FSMTransition<TKey>` and `TransitionRequest` implementations, and the type-keyed extension methods. |
| `HereticalSolutions.FSM.Concurrent` | `ConcurrentStateMachineDecorator<TKey, TBaseState>`, a thread-safe wrapper over any `IFSMStateMachine<TKey, TBaseState>` that serializes whole logical operations — each transition together with the queue drain that follows it. |

All packages target `net10.0`, are MIT-licensed, and depend only on other
Heretical Framework packages and the BCL.

## Event surface

The state machine and its transition requests expose their events as the erased
`ISubscribable` handle. Attach a handler with the Delegates convenience extensions
`Subscribe<T1>`/`Subscribe<T1, T2>` (from `HereticalSolutions.Delegates`), which return an
`ISubscription` you can store and unsubscribe through:

```csharp
using HereticalSolutions.Delegates;

var subscription = machine.OnCurrentStateChangeStarted.Subscribe<MyState, MyState>(
    (previous, next) => { /* ... */ });

// later
subscription.Unsubscribe();
```

`OnTransitionFired` publishes the fired `IFSMTransition<TKey>`; the request's
`OnPreviousStateExited`/`OnNextStateEntered` publish the exited/entered `TBaseState`.

## Example

```csharp
using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM;
using HereticalSolutions.FSM.Builders;

var machine = new StateMachineBuilder<string, MyState>()
    .New(myBroadcastFactory)
    .AddState("idle", new IdleState())
    .AddState("run", new RunState())
    .AddTransition(new FSMTransition<string>("go", "idle", "run"))
    .SetInitialState("idle")
    .Build();

await machine.Handle("go", asyncContext);
```

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/FSM
```

Builds both target frameworks, runs the contract and behavior tests, inspects package/provenance,
and compiles isolated consumers with the exact declared closures (contracts-only, implementation,
and Concurrent).

See the [module dossier](../../docs/migration/modules/fsm-interfaces.md).
