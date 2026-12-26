# FlowPipeline.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The FlowPipeline demonstration of the flow pipeline family, packaged as a Git-installable UPM
**source** package with DearImGui UI in the standard module layout:

```text
modules/FlowPipeline.Sample.Unity/
├── migration.json                 # provenance: recreated files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.flowpipeline.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        └── Runtime/               # asmdef + runtime scripts
            ├── Heretical.FlowPipeline.Sample.Unity.CoreCLR.asmdef
            ├── FlowPipelineSampleBehaviour.cs
            ├── FlowPipelineSampleController.cs
            └── FlowPipelineSampleUI.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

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

## Provenance

Recreated from source repo samples (`Assets/Games/Samples/System and procedures sequential sample/`
and `Assets/Games/Samples/System and procedures async sample/`) at pin
`e095e8099479b0028f83e968934f43380af4cd0d`. Original samples were console-based
(Debug.Log) and complex (persistence, serialization); new version provides simplified
interactive DearImGui UI with real-time statistics.

## License

MIT — see LICENSE.md.
