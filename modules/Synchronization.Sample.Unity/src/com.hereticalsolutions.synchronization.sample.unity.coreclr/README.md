# Synchronization Unity Sample (Unity 7 CoreCLR)

The Synchronization demonstration for the Heretical Framework synchronization stack, packaged as a Git-installable UPM source package with DearImGui UI.

## Contents

- **SynchronizationSampleBehaviour**: MonoBehaviour that hosts the DearImGui UI.
- **SynchronizationSampleController**: Manages the timer lifecycle and tracks statistics.
- **SynchronizationSampleUI**: DearImGui UI displaying timer operations and results.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Create a GameObject with a Camera component.
3. Add the `SynchronizationSampleBehaviour` component.
4. Press Play to see the DearImGui UI.

## Features

- Start/stop/reset timer operations
- Real-time statistics (timer running status, elapsed time, timer count)
- Recent operations log

## Dependencies

- DearImGui.Unity (UPM) — projected at build time.
- Synchronization.*, Repositories.*, Metadata.*, Logging.* (NuGet) — consumed at project level first (Option-C).

## License

MIT — see LICENSE.md.
