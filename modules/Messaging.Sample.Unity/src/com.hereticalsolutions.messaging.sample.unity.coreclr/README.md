# Messaging Unity Sample (Unity 7 CoreCLR)

The Message Bus demonstration for the Heretical Framework messaging stack, packaged as a Git-installable UPM source package with DearImGui UI.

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

## License

MIT — see LICENSE.md.
