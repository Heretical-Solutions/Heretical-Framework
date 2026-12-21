# HereticalSolutions.Networking.Interfaces

Engine-independent transport-agnostic netcode contracts for the Heretical Framework: the
network engine lifecycle and runtime context, the transport adapter/connection/event
contracts, the handler registry, packet handling and the packet-id codec, subsystem state,
the protocol-graph configuration, and the delivery-intent and transport-event enums — the
contract surface the core engine and the transport adapters bind to.

## Package

- Package ID: `HereticalSolutions.Networking.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: none — BCL only (`System`, `System.Collections.Generic`)
- License: MIT (first-party code)

Contains the source `Networking.Interfaces` folder (12 `.cs` files at the pinned revision):
the engine contracts (`INetworkEngine`, `INetworkEngineContext`, `ISubSystemGetContext`),
the transport contracts (`ITransportAdapter`, `ITransportConnection`, `ITransportEvent`),
the packet contracts (`IHandlerRegistry`, `IPacketHandler`, `IPacketHeaderParser`), the
protocol-graph configuration (`IProtocolGraphConfig`, `ISubSystemProtocolConfig`,
`IStateProtocolConfig`, `IPacketRoutingRule`), and the enums (`EDeliveryIntent`,
`ETransportEventKind`) — 15 public types in total. It does not contain the core
`Networking` engine family, the `Networking.LiteNetLib` transport family, the
`Networking.Tests` fixtures, the `Networking.ECS*`/`Networking.UDPHolepunch` families, the
V1 `Networking.File transfer` family (excluded per D-007), the `.meta` sidecars, or the
source process documents (`IMPLEMENTATION_PLAN.md`, `PROGRESS.md`, `Architecture.md`).

The source namespace `HereticalSolutions.Networking` carries no generation suffix and
lands verbatim; the namespace is preserved because the source consumers (the core engine,
the LiteNetLib transport, and the tests) resolve these contracts through the enclosing
`HereticalSolutions.Networking.*` namespaces — see the dossier.

## Example

```csharp
using System;
using HereticalSolutions.Networking;

INetworkEngine engine = null; // supplied by the core engine module

void HandlePacket(int connectionId, ReadOnlySpan<byte> payload, INetworkEngineContext context)
{
    context.Send(connectionId, payload, EDeliveryIntent.ReliableOrdered);
}
```

## Scope

This package is the contracts boundary of the Networking family: the source interfaces
folder is imported as its own top-level module, and the core engine
(`HereticalSolutions.Networking`) and the transport adapters (e.g.
`HereticalSolutions.Networking.LiteNetLib`) will reference it as separate future
candidates. The package is contract-only — no concrete implementation of any contract
lives here (pinned by the authored contract-shape tests). There is no DI binder in the
source folder (binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Networking.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (19 tests: reflection
contract-shape pins for all 13 interfaces, stable enum-member pins for both enums, and the
contracts-package-carries-no-implementations invariants), inspects package/provenance,
verifies the import hashes against the pinned source revision, and runs the clean-consumer
case (the package closure is first-party-free: exactly this package).

See the [module dossier](../../docs/migration/modules/networking-interfaces.md).