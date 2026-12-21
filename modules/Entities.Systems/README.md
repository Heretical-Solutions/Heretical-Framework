# HereticalSolutions.Entities.Systems

Frame-systems composition for the Heretical Framework entity runtime: declared
game systems tick against a game context inside a staged `FlowPipeline` graph,
executed by a sync-native wave walker — no Task/async machinery — over the
already-landed `HereticalSolutions.FlowPipeline` implementation and its
contracts. The package lands the source `EntitiesV2.Systems` folder as
`HereticalSolutions.Entities.Systems`.

## Package

- `HereticalSolutions.Entities.Systems`: four source types —
  `ISystem<TContext>` (one system ticking against the game context),
  `SystemsComposer<TContext>` (named stages appended in declaration order;
  systems registered at stage ends in registration order, each wrapped in an
  exception guard so a throwing system does not kill the frame's remaining
  systems; compiled once at startup into a per-frame tick delegate),
  `SyncWaveExecutor` (executes a frozen graph as strictly sequential,
  dependency-ordered waves of `Action` operations via topological waves —
  rejecting parallel branches and cycles — avoiding the sync-over-async
  hardlock hazard of the pipeline's sync compiler in headless runners), and
  `FrameLoop` (fixed/variable timestep driver: the variable graph ticks every
  frame; the fixed graph ticks as many times as the accumulator allows, and is
  also the rollback/resimulation entry point). It depends on
  `HereticalSolutions.FlowPipeline` and
  `HereticalSolutions.FlowPipeline.Interfaces` at `0.1.0-alpha.1`; zero
  third-party dependencies.

The package targets `net10.0`; tests target `net10.0`. Source namespace
`HereticalSolutions.Entities.V2.Systems` becomes `HereticalSolutions.Entities.Systems`
(D-015); the source's `FlowPipelineV2`/`FlowPipelineV2.Factories` usings map
onto the landed `HereticalSolutions.FlowPipeline` and
`HereticalSolutions.FlowPipeline.Factories` namespaces. The landed files carry
no Unity references and no Arch dependency (the source folder's shared test
compilation context included `Arch.Core`, but neither body uses an Arch type).

## Example

```csharp
using HereticalSolutions.Entities.Systems;

sealed class InputSystem : ISystem<GameContext>
{
    public void Tick(GameContext context) { /* read input */ }
}

var composer = new SystemsComposer<GameContext>();
composer.AddStage("Input").AddSystem("Input", "input", new InputSystem());
composer.AddStage("Simulation").AddSystem("Simulation", "sim", new SimSystem());

Action<CancellationToken> tick = composer.Compile();

var loop = new FrameLoop(tick, fixedTick, fixedDeltaTime: 1f / 60f);
loop.Tick(deltaTime); // fixed graph as many times as the accumulator allows
```