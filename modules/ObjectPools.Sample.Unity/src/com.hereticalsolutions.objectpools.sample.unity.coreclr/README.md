# Object Pools Unity Sample (Unity 7 CoreCLR)

The Object Pools demonstration for the Heretical Framework object pools stack, packaged as a Git-installable UPM source package with DearImGui UI.

## Contents

- **ObjectPoolsSampleBehaviour**: MonoBehaviour that hosts the DearImGui UI.
- **ObjectPoolsSampleController**: Manages the pool lifecycle and tracks statistics.
- **ObjectPoolsSampleUI**: DearImGui UI displaying pool operations and results.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Create a GameObject with a Camera component.
3. Add the `ObjectPoolsSampleBehaviour` component.
4. Press Play to see the DearImGui UI.

## Features

- Pop/push pool elements
- Real-time statistics (pool size, active/available counts)
- Recent operations log

## Dependencies

- DearImGui.Unity (UPM) — projected at build time.
- ObjectPools.*, Allocations.*, Repositories.*, Metadata.*, Logging.* (NuGet) — consumed at project level first (Option-C).

## License

MIT — see LICENSE.md.
