# Synchronization.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The Synchronization demonstration of the synchronization family, packaged as a Git-installable UPM
**source** package with DearImGui UI in the standard module layout:

```text
modules/Synchronization.Sample.Unity/
├── migration.json                 # provenance: recreated files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.synchronization.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        └── Runtime/               # asmdef + runtime scripts
            ├── Heretical.Synchronization.Sample.Unity.CoreCLR.asmdef
            ├── SynchronizationSampleBehaviour.cs
            ├── SynchronizationSampleController.cs
            └── SynchronizationSampleUI.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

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

## Provenance

Recreated from source repo samples (`Assets/Games/Samples/Persistent timer with serialization sample/`
and `Assets/Games/Samples/Runtime timer with serialization sample/`) at pin
`e095e8099479b0028f83e968934f43380af4cd0d`. Original samples were console-based
(Debug.Log) and complex (persistence, serialization); new version provides simplified
interactive DearImGui UI with real-time statistics.

## License

MIT — see LICENSE.md.
