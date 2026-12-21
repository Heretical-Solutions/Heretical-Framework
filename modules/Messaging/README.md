# HereticalSolutions.Messaging

Engine-independent pooled message bus for the Heretical Framework. The module
lands the framework's `MessagingV2` family as three packages:

| Package | Contents |
|---|---|
| `HereticalSolutions.Messaging.Interfaces` | The contracts: `IMessageBus` / `IMessageSender` / `IMessageSubscribable`, the pooled `MessageLease` currency, the `MessagePoolConfiguration` sizing surface, the `IMessageBusFactory` contract, and the internal channel plumbing contracts. Depends on `Delegates.Interfaces`, `LifetimeManagement.Interfaces`, `ObjectPools.Interfaces`, and `Allocations.Interfaces`. |
| `HereticalSolutions.Messaging` | The core runtime: the type-routed `MessageBus` with pooled, activator-allocated message instances, mailbox posting with snapshot delivery, dynamic per-type registration, and the `MessageBusFactory`. Depends on the contracts package plus `Delegates.Interfaces`, `ObjectPools` (+ `.Interfaces`), `Allocations` (+ `.Interfaces`), `Repositories.Interfaces`, `Logging` (+ `.Interfaces`), and `LifetimeManagement.Interfaces`. |
| `HereticalSolutions.Messaging.Concurrent` | The thread-safe satellite: `ConcurrentMessageBus` (lock-ordered registry/mailbox/pool synchronization over the concurrent delegate factories), the lock-synchronized channel factory, and the `MainThreadCommand` / `MainThreadCommandDispatcher` cross-thread work handoff. Depends on the core package plus `Delegates.Concurrent`, `ObjectPools` (+ `.Interfaces`), `Allocations` (+ `.Interfaces`), `Repositories.Interfaces`, `Logging.Interfaces`, and `Asynchronous`. |

Messages are plain user classes routed by their closed type. A popped instance
is pooled: handlers must not retain message references, and every lease must be
paired with exactly one `Send`/`Post`. The core bus is single-threaded; the
concurrent bus documents its own threading model. Hot paths
(`Pop`/`Send`/`Post`/`DeliverMailbox`) produce no GC allocations after
warm-up.

## Migration notes

The source `MessagingV2` family compiled as one Unity assembly and consumed the
generation-1 `ObjectPools.Managed` managed-pool and `Repositories` factory
surfaces. The landing retargets the pool construction to the accepted merged
lease-pool surface (`ILeasePool<object>`, `LeaseObjectPoolBuilder<object>`,
`PoolPolicy` with the allocation-context amount resolvers, and
`LockSyncStrategy` for the concurrent variant) and the repository seam to the
merged `IRepositoryFactory` contract, preserving the public messaging API and
the original allocation-rule semantics exactly. The DI binder defers to a future
`Messaging.DI` module. Full provenance, the migration change list, and the
consumer closures are recorded in [`migration.json`](migration.json); the
dossier is [`docs/migration/modules/messaging.md`](../../docs/migration/modules/messaging.md).

All packages target `net10.0` and carry no third-party dependency.