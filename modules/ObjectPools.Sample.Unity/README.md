# ObjectPools.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The Object Pools demonstration of the object pools family, packaged as a Git-installable UPM
**source** package with DearImGui UI in the standard module layout:

```text
modules/ObjectPools.Sample.Unity/
├── migration.json                 # provenance: recreated files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.objectpools.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        └── Runtime/               # asmdef + runtime scripts
            ├── Heretical.ObjectPools.Sample.Unity.CoreCLR.asmdef
            ├── ObjectPoolsSampleBehaviour.cs
            ├── ObjectPoolsSampleController.cs
            └── ObjectPoolsSampleUI.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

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

## Provenance

Recreated from source repo samples (`Assets/Games/Samples/Pool with address variant and timer sample/`
and `Assets/Games/Samples/Resizable game object pool sample/`) at pin
`e095e8099479b0028f83e968934f43380af4cd0d`. Original samples were console-based
(Debug.Log) and complex (Zenject DI); new version provides simplified interactive DearImGui
UI with real-time statistics.

## License

MIT — see LICENSE.md.
