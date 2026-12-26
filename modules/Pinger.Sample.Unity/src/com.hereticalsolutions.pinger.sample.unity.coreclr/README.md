# Pinger Unity Sample (Unity 7 CoreCLR)

The Pinger demonstration for the Heretical Framework delegate stack, packaged as a Git-installable UPM source package with DearImGui UI.

## Contents

- **PingerSampleBehaviour**: MonoBehaviour that hosts the DearImGui UI.
- **PingerSampleController**: Manages the pinger lifecycle and tracks statistics.
- **PingerSampleUI**: DearImGui UI displaying pinger operations and results.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Create a GameObject with a Camera component.
3. Add the `PingerSampleBehaviour` component.
4. Press Play to see the DearImGui UI.

## Features

- Subscribe/unsubscribe to pinger events
- Real-time statistics (subscription status, ping count)
- Recent ping log

## Dependencies

- DearImGui.Unity (UPM) — projected at build time.
- Delegates.*, Repositories.*, ObjectPools.*, Metadata.*, Logging.* (NuGet) — consumed at project level first (Option-C).

## License

MIT — see LICENSE.md.
