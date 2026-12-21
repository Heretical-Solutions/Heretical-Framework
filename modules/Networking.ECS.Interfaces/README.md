# HereticalSolutions.Networking.ECS.Interfaces

Engine-independent contracts for ECS-oriented networking in the Heretical Framework.

## Package

- Package ID: `HereticalSolutions.Networking.ECS.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Entities.Interfaces` (entity identity contracts)
- License: MIT

Contains the Networking.ECS contract surface: the network entity manager and mode/runtime
facades (`INetworkEntityManager`, `INetworkRuntime`, `IModeContext`, `ENetworkMode`), the
transport contracts (`INetworkPeer`, `IConnection`, `IRawPacket`, `NetEvent`,
`INetEventListener` with the peer/connection/event enums and `EChannel`/`EDeliveryIntent`),
the batched packet surface (`IPacketBuilder`, `IPacketFragmenter`, `IPacketCompressor`), the
component serialization contracts including the bit writer/reader surface
(`IComponentSerializer<T>`, `IPrimitiveCodec<T>`, `BitWriter`, `BitReader`), the game-state
snapshot model (`GameState`, `EntityState`, `IDirtyTracker`, `IGameStatePacker`,
`IFullRepresentation`, `IStateBuffer`, the `NetEntityID` identity with `INetEntityRefMap` and
the replication DTOs `DirtyView`/`DirtyTickEntry`/`DirtyEntityRecord`/`GameStatePacket`), the
pluggable handshake protocol and packets, server discovery and reconnection tickets, the PVS
and client-prediction contracts, and the replication server/client and session contracts.

`BitWriter`, `BitReader`, `DirtyView` (with `DirtyTickEntry`/`DirtyEntityRecord`), and
`GameStatePacket` are declared in the un-landed `Networking.ECS` core folder at the source pin
but are part of this package by an owner-approved boundary change (2026-12-17): the contracts'
public signatures reference them, so the future Networking.ECS core import must reference these
types from this package rather than re-declare them.

It does not contain the Networking.ECS core implementation (packer, dirty ring, serializers,
LiteNetLib transport, tests), `.meta` files, asmdefs, or the discarded `Core` assembly. This is
a parallel family to the Networking core contracts (`HereticalSolutions.Networking.Interfaces`);
the duplicate simple name `EDeliveryIntent` in `HereticalSolutions.Networking.ECS.Transport` is
intentional and independent of the Networking core's enum of the same name.

## Example

```csharp
using HereticalSolutions.Networking.ECS.Transport;

// The delivery intent and channel enums segregate traffic on a peer.
EChannel channel = EChannel.GameState;
EDeliveryIntent intent = EDeliveryIntent.ReliableSequenced;

// peer comes from the Networking.ECS transport implementation (future candidate).
peer.Send(connection, payload, channel, intent);
```