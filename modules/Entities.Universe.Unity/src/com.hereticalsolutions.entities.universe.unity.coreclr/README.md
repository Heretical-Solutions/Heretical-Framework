# com.hereticalsolutions.entities.universe.unity.coreclr

Unity 7 CoreCLR profile adapter for the Heretical Framework entity universe.

- Authored against the landed engine-independent universe stack (no source
  import; provenance in the module's `migration.json`).
- Runtime assembly: `Heretical.Entities.Universe.Unity.CoreCLR`.
- Installed via a Git URL pointing at this package inside the public
  `Heretical-Framework` repository:
  `https://github.com/Heretical-Solutions/Heretical-Framework.git?path=/modules/Entities.Universe.Unity/src/com.hereticalsolutions.entities.universe.unity.coreclr`
- Supported runtime: Unity 7000.0 CoreCLR editor (net10.0 dependency profile).
  The legacy Mono/netstandard profile, when authored, ships separately as
  `com.hereticalsolutions.entities.universe.unity` and must not be installed
  together with this one.

## Dependencies (Option C)

This package declares **no package dependencies**: a UPM package cannot resolve
its own dependencies. The consuming project installs the framework NuGet
packages at the project level first, then this adapter. The direct set:

- `HereticalSolutions.Entities.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.Universe.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.Multiworld` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.ArchECS` `0.1.0-alpha.1`

and their first-party transitive closure (resolved automatically by NuGet):

- `HereticalSolutions.Entities` `0.1.0-alpha.1`
- `HereticalSolutions.Entities.Snapshots` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools.Interfaces` `0.1.0-alpha.1`
- `HereticalSolutions.ObjectPools` `0.1.0-alpha.1`
- `HereticalSolutions.Allocations` `0.1.0-alpha.1`

`Arch` `2.1.0` (exact) arrives transitively through
`HereticalSolutions.Entities.ArchECS` — it is the existing reviewed third-party
dependency of that package, not a new election of this adapter.

The `Runtime` and `Tests/EditMode` asmdefs reference the framework DLLs by bare
name through `precompiledReferences`; they resolve against the
project-provided DLLs via the generated ReferencePath bridge
(`eng/unity-nuget-reference-path.py` in the consuming project,
`docs/migration/upm-distribution.md` section 9). `UnityEngine` is provided by
the editor and needs no reference.

## Contents

- `Runtime/`:
  - `UniverseHost` — the Unity-host composition root: creates the universe,
    creates and registers host-owned `ArchECSEntityManager` domains
    (`CreateDomain`), and owns their combined disposal (the universe never
    disposes registered managers; the host disposes the managers it created).
    Every lifecycle, scheduling, and projection operation is the universe's own
    surface, reached through `Universe`.
  - `UniverseTickBehaviour` — the host-side tick driver: advances the
    universe's scheduled ticks from the Unity update loop at a fixed rate with
    a bounded catch-up budget. One driver tick is exactly one universe tick —
    the tick-aligned structural command drain and the scheduled operations run
    in the universe's declared sequential order; the driver composes that
    lifecycle and never parallelizes or reorders it. `RunFrame(deltaTime)` is
    the deterministic seam (headless loops, EditMode tests, custom update
    paths); `Update` feeds it the engine delta time while enabled.
- `Tests/EditMode/`: host bootstrap/disposal-coherence tests, tick-driver
  composition tests (fixed rate, bounded catch-up and the drop policy,
  command drain at the tick, scheduled-operation execution, failed-operation
  reporting, attach/detach/disposed-host lifecycle), and projection/host
  binding tests (bridge projection resolve/copy, despawn cleanup through the
  registered path).

## Scope boundaries

This adapter is the Unity HOST integration for the universe. It is not a Unity
ECS rewrite, and it is not a networking adapter: LiteEntitySystem-in-Unity is
separate work (the LES package's Unity extensions and transport story differ).
The engine-independent view-binding seam (`ViewBindingRequest` / `IViewBinder`)
is composed by consumers through the universe's spawn pipeline; a concrete
Unity view binder (prefab/pool instantiation) is a follow-on host-binding
surface, not part of this minimal adapter. Disk persistence of universe
snapshots is likewise composed directly from the universe's snapshot surface
(`UniverseSnapshotStore`, `UniverseSnapshotRecord`) — the adapter adds no
persistence seam of its own.

## Tests

EditMode tests compile only when the consuming project lists the package under
`"testables"` in `Packages/manifest.json`
(`docs/migration/upm-distribution.md` section 8).

## License

MIT. See `LICENSE.md`.