# HereticalSolutions.Networking.LiteNetLib

Engine-independent LiteNetLib reliable-UDP transport adapter for the Heretical
Framework: the LiteNetLib implementation of the landed `HereticalSolutions.Networking`
transport contracts (`ITransportAdapter`, `ITransportConnection`,
`ITransportEvent`, `IPacketHeaderParser`, `EDeliveryIntent`, `ETransportEventKind`).

## Package

- Package ID: `HereticalSolutions.Networking.LiteNetLib`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.Networking.Interfaces` and
  `HereticalSolutions.Logging.Interfaces` at `0.1.0-alpha.1`, plus the exact-pinned
  third-party `LiteNetLib` `[2.1.5]` (MIT; zero transitive dependencies)
- License: MIT (first-party code)

Contains the source `Networking.LiteNetLib` folder (6 `.cs` files at the pinned
revision): `DeliveryIntentMapper` (bidirectional delivery-intent mapping with
`ReliableOrdered` fallbacks), `LiteNetLibHeaderParser` (length-prefixed uint16-LE
UTF-8 packet-id codec over spans), `LiteNetLibTransportAdapter` (host/client
lifecycle, connection registry under a lock, pooled event dequeue, full
`INetEventListener` implementation), `LiteNetLibTransportConnection`
(`NetPeer`-backed connection identity; the `NetPeer` property is the module's
LiteNetLib escape hatch), `LiteNetLibTransportEvent` (pooled mutable transport
event), and `LiteNetLibTransportEventQueue` (`ConcurrentQueue` + `ConcurrentBag`
pool prewarmed with 64 events).

The source namespace `HereticalSolutions.Networking.LiteNetLib` is preserved
verbatim, so the contracts resolve through enclosing-namespace lookup into
`HereticalSolutions.Networking` without any `using` directive — see the dossier.
Source behavior preserved verbatim, including two deliberate quirks: the adapter
exposes a public `Dispose()` although `ITransportAdapter` does not declare
`IDisposable`, and `OnConnectionRequest` accepts every request via
`AcceptIfKey(string.Empty)`. These are source-surface facts, not defects fixed
during import.

## Example

```csharp
using System;
using System.Text;
using HereticalSolutions.Networking;
using HereticalSolutions.Networking.LiteNetLib;

var adapter = new LiteNetLibTransportAdapter();
adapter.StartHost(9000, maxConnections: 32);

try
{
    while (adapter.IsRunning)
    {
        adapter.Poll();

        while (adapter.TryDequeueEvent(out var transportEvent))
        {
            switch (transportEvent.Kind)
            {
                case ETransportEventKind.Packet:
                    Console.WriteLine(
                        $"packet on connection {transportEvent.ConnectionId}");
                    break;
            }
        }

        adapter.Broadcast(
            Encoding.UTF8.GetBytes("hello"), EDeliveryIntent.Unreliable);
    }
}
finally
{
    adapter.Stop();
}
```

## Scope

This package is one LiteNetLib transport adapter over the landed Networking
contracts. It does not contain the `Networking` core engine family, the
`Networking.Interfaces` contracts (a package dependency), the `Networking.ECS*`
or `Networking.UDPHolepunch` families, the `.meta` sidecars, or any Unity
payload. There is no DI binder in the source folder (binder-less).

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/Networking.LiteNetLib
```

Builds the package on `net10.0`, runs the authored deterministic test suite
(delivery-intent mapper round-trips and fallback arms, header-parser
round-trips and boundary cases, event-queue FIFO/pool semantics, null-peer
connection guards, adapter no-op lifecycle), inspects package/provenance, and
verifies the import hashes against the pinned source revision.

**Known gap:** real `NetManager` host/client UDP loopback behavior is not
covered by the deterministic suite — it is timing- and environment-dependent
and is recorded as a gap in the dossier rather than fabricated as a test.

See the [module dossier](../../docs/migration/modules/networking-litenetlib.md).