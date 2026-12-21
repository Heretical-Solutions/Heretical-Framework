# HereticalSolutions.Networking

The protocol-graph-driven netcode core for the Heretical Framework: the network engine
(engine lifecycle, restrictive/permissive global guard, packet router, per-subsystem
finite-state-machine executors, handler registry), the fluent engine builder with JSON
protocol-config loading and graph validation, the named state base and FSM state-name
extensions, and the serializable protocol-graph DTOs.

## Package

- Package ID: `HereticalSolutions.Networking`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: first-party `HereticalSolutions.Networking.Interfaces`,
  `HereticalSolutions.FSM.Interfaces`, `HereticalSolutions.FSM`,
  `HereticalSolutions.Logging.Interfaces`, `HereticalSolutions.Asynchronous`,
  `HereticalSolutions.Delegates.Interfaces`, `HereticalSolutions.Delegates`,
  `HereticalSolutions.ObjectPools`, `HereticalSolutions.Bags.NonAlloc`; third-party
  `Newtonsoft.Json` `[13.0.3]` (exact pin, MIT — protocol-graph JSON loading and DTO
  serialization; see `THIRD_PARTY_NOTICES.md` and `docs/migration/third-party-ledger.md`)
- License: MIT (first-party code)

Contains the source `Networking` core folder (15 `.cs` files at the pinned revision):
the engine (`NetworkEngine`, `PacketRouter`, `GlobalGuard`, `HandlerRegistry`,
`SubSystemExecutor`), the builders (`NetworkEngineBuilder`,
`ProtocolGraphConfigLoader`, `ProtocolGraphValidator`), the factory
(`NetworkEngineFactory`), the state extensions (`NamedStateBase`,
`FSMStateNameExtensions`), and the protocol DTOs (`ProtocolGraphConfig`,
`SubSystemConfig`, `StateConfig`, `PacketRoutingRule`). It does not contain the
`Networking.Interfaces` contracts (landed as the sibling `HereticalSolutions.Networking.Interfaces`
package), the `Networking.Tests` fixtures beyond the re-hosted source test files, the
`Networking.LiteNetLib` transport family, the `Networking.ECS*`/`Networking.UDPHolepunch`
families, the V1 `Networking.File transfer` family (excluded per D-007), the `.meta`
sidecars, or the source process documents (`IMPLEMENTATION_PLAN.md`, `PROGRESS.md`,
`Architecture.md`).

The source namespace tree `HereticalSolutions.Networking.{Core,Protocol,Builders,Factories,Extensions}`
carries no generation suffix and lands verbatim; the contracts resolve through the
enclosing `HereticalSolutions.Networking` namespace.

The FSM surface is retargeted onto the accepted FSM contracts (see the module dossier):
`NamedStateBase` implements `IFSMState`, subsystem machines are
`IFSMStateMachine<string, NamedStateBase>` (string state-name keys, the key type the
accepted FSM documents for runtime-built/networking graphs), and the builder's reflective
`AddState<T>` seam is replaced by the accepted builder's direct key-based `AddState(key, state)`.

## Example

```csharp
using System.Collections.Generic;

using HereticalSolutions.Networking;
using HereticalSolutions.Networking.Builders;
using HereticalSolutions.Networking.Factories;
using HereticalSolutions.Networking.Protocol;

// A protocol graph: one subsystem, one state, one routed packet.
var config = new ProtocolGraphConfig
{
	ProtocolName = "MyProtocol",
	GlobalGuardState = "UNAUTHENTICATED",
	SubSystems = new Dictionary<string, SubSystemConfig>
	{
		["MainTrack"] = new SubSystemConfig
		{
			InitialState = "IDLE",
			States = new Dictionary<string, StateConfig>
			{
				["IDLE"] = new StateConfig
				{
					AllowedPackets = new Dictionary<string, PacketRoutingRule>
					{
						["Login"] = new PacketRoutingRule
						{
							Handler = "LoginHandler",
							NextState = "PLAYING",
						}
					}
				}
			}
		}
	}
};

var handlerRegistry = new HereticalSolutions.Networking.Core.HandlerRegistry();
handlerRegistry.Register("LoginHandler", myPacketHandler);

// myPacketHeaderParser: an IPacketHeaderParser implementation (packet-id codec).
INetworkEngine engine = NetworkEngineFactory.Build(
	config,
	handlerRegistry,
	myPacketHeaderParser);

engine.Start(myTransportAdapter, config, handlerRegistry);

while (engine.IsRunning)
{
	engine.Poll();
	// host frame work
}

engine.Stop();
```

State types derive from `HereticalSolutions.Networking.Extensions.NamedStateBase` and are
registered on the builder before `Build()`; the builder validates the graph, constructs one
`IFSMStateMachine<string, NamedStateBase>` per subsystem, and wires routing rules from the
protocol graph. Protocol graphs can equally be loaded from JSON with
`ProtocolGraphConfigLoader.Load(path)` and checked with `ProtocolGraphValidator.Validate`.