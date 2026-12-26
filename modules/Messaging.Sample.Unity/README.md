# Messaging.Sample.Unity — UPM sample module (Unity 7 CoreCLR profile)

The Message Bus demonstration of the messaging family, packaged as a Git-installable UPM
**source** package with DearImGui UI in the standard module layout:

```text
modules/Messaging.Sample.Unity/
├── migration.json                 # provenance: recreated files, authored files, exclusions
├── README.md                      # this file
└── src/
    └── com.hereticalsolutions.messaging.sample.unity.coreclr/   # UPM package root
        ├── package.json
        ├── LICENSE.md, README.md
        └── Runtime/               # asmdef + runtime scripts
            ├── Heretical.Messaging.Sample.Unity.CoreCLR.asmdef
            ├── MessageBusSampleBehaviour.cs
            ├── MessageBusSampleController.cs
            └── MessageBusSampleUI.cs
```

The UPM package root is the nested folder containing `package.json` — NOT the module
folder itself. Unity's Package Manager resolves the package from the `package.json` at
that path.

## Contents

- **MessageBusSampleBehaviour**: MonoBehaviour that hosts the DearImGui UI.
- **MessageBusSampleController**: Manages the message bus lifecycle and tracks statistics.
- **MessageBusSampleUI**: DearImGui UI displaying message bus operations and results.

## Usage

1. Install this package via Git URL in your Unity 7 CoreCLR project.
2. Create a GameObject with a Camera component.
3. Add the `MessageBusSampleBehaviour` component.
4. Press Play to see the DearImGui UI.

## Features

- Send generic messages (immediate delivery)
- Send mailbox messages (queued delivery)
- Subscribe/unsubscribe to messages
- Real-time statistics (messages sent/received, subscription status)
- Recent message log

## Dependencies

- DearImGui.Unity (UPM) — projected at build time.
- Messaging.*, Delegates.*, Repositories.*, ObjectPools.*, Metadata.*, Logging.* (NuGet) — consumed at project level first (Option-C).

## Provenance

Recreated from source repo samples (`Assets/Games/Samples/Message bus sample/` and
`Assets/Games/Samples/Non allocating message bus sample/`) at pin
`e095e8099479b0028f83e968934f43380af4cd0d`. Original samples were console-based
(Debug.Log); new version provides interactive DearImGui UI with real-time statistics.

## License

MIT — see LICENSE.md.
