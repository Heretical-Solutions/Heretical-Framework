# HereticalSolutions.Messaging.Interfaces

Contracts-only boundary promotion (D-026/D-027) of the Messaging family: the typed
message-bus contracts (`IMessageBus`, `IMessageChannel`, `IMessageSender`,
`IMessageSubscribable`, `MessageLease`, `MessagePoolConfiguration`,
`IMessageBusFactory`) plus the `Factories/IMessageBusFactory` contract.

Promoted to a top-level module per D-077/D-101 (all other `.Interfaces` packages
are top-level modules). Depends only on four contract modules —
`Delegates.Interfaces`, `LifetimeManagement.Interfaces`,
`ObjectPools.Interfaces`, `Allocations.Interfaces` — and carries two
`InternalsVisibleTo` links to `HereticalSolutions.Messaging` and
`HereticalSolutions.Messaging.Concurrent` (Grid precedent).

BCL-only third-party surface: zero `PackageReference`, zero Unity coupling.
