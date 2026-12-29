# FlowPipeline Unity Sample (Unity 7 CoreCLR)

The FlowPipeline demonstration for the Heretical Framework flow pipeline stack, packaged as a Git-installable UPM source package with DearImGui UI.

## Contents

- **FlowPipelineSampleBehaviour**: MonoBehaviour that hosts the DearImGui UI.
- **FlowPipelineSampleController**: Manages the pipeline lifecycle and tracks statistics.
- **FlowPipelineSampleUI**: DearImGui UI displaying pipeline operations and results.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Create a GameObject with a Camera component.
3. Add the `FlowPipelineSampleBehaviour` component.
4. Press Play to see the DearImGui UI.

## Features

- Start/stop/reset pipeline operations
- Real-time statistics (pipeline running status, steps completed, current step)
- Recent steps log

## Dependencies

- DearImGui.Unity (UPM) — projected at build time.
- FlowPipeline.*, Repositories.*, Metadata.*, Logging.* (NuGet) — consumed at project level first (Option-C).

## License

MIT — see LICENSE.md.
