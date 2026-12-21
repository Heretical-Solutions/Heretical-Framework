# HereticalSolutions.WorkerThreads.Tickets

Engine-independent worker-thread ticket processing for the Heretical
Framework: the default job ticket, the default ticket worker over the
resource-handle registry, and the ticket worker-thread controller that
resolves pending tickets on a dedicated named thread.

## Package

- Package ID: `HereticalSolutions.WorkerThreads.Tickets`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies:
  - `HereticalSolutions.WorkerThreads.Tickets.Interfaces` — the ticket family
    contracts this package implements into the shared namespace
    `HereticalSolutions.WorkerThreads.Tickets`
  - `HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces` — the
    `IResourceHandleRegistry<TResource, THandle>` contract backing the
    job-ticket registry
  - `HereticalSolutions.Logging.Interfaces` + `HereticalSolutions.Logging` —
    the `ILogger`/`ESeverity` contracts and the logging extension methods
  - `HereticalSolutions.Synchronization.Interfaces` — the `ISynchronizable`
    contract the ticket worker implements
- License: MIT (first-party code)

Contains the source `Worker threads.Tickets` core folder (3 `.cs` files at the
pinned revision): `DefaultJobTicket<TTicketID>` (the default mutable job
ticket: `NONE` status and default id at construction),
`DefaultTicketWorker<TTicketID, TJobTicket>` (allocates tickets from the
registry, disposes them with registry removal and field reset, and drives
sleep/resume through `ISynchronizable.Synchronize`), and
`TicketWorkerThreadController<TTicketID, TJobTicket>` (a dedicated thread
named "Ticket Worker" that waits on a caller-supplied
`ManualResetEventSlim`, copies the registry, resolves `PENDING` tickets via
the caller-supplied delegate to `SUCCESS`/`FAIL`, pauses itself when nothing
is pending, and shuts down cleanly on cancellation).

## Example

```csharp
using System;
using System.Collections.Generic;
using System.Threading;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Builders;
using HereticalSolutions.WorkerThreads.Tickets;

// A host supplies the registry (here a simple in-memory one), the work
// delegate, the wait event, a buffer, and a logger.
var registry = new JobTicketRegistry();
ManualResetEventSlim waitEvent = new ManualResetEventSlim(true);

var controller = new TicketWorkerThreadController<JobTicket, int>(
    registry,
    ticket => RunWork(ticket),          // the delegate resolves each ticket
    new List<JobTicket>(),
    waitEvent,
    logger);

var worker = new DefaultTicketWorker<JobTicket, int>(
    controller,
    new List<JobTicket>(),
    logger);

controller.StartWorkerThread();          // the thread begins processing

JobTicket ticket = worker.NewTicket();   // allocated PENDING in the registry

worker.Synchronize();                    // resumes an idle thread when tickets are pending

worker.DisposeTicket(ticket);            // removes it from the registry

controller.StopWorkerThread();           // clean cancellation shutdown
worker.Dispose();
```

Start the controller from a `STOPPED` state; the worker thread then waits on
the supplied event. `PauseWorkerThread` resets it, `ResumeWorkerThread` sets
it, and `DefaultTicketWorker.Synchronize` restarts or resumes the thread as
the states require (`STOPPED` → start; `IDLE` with a pending ticket →
resume). `StopWorkerThread` requests cancellation; the thread observes it at
the top of its loop and reaches `STOPPED` — including when it was blocked in
the wait at cancellation time.

## Scope

This package is the implementation half of the WorkerThreads.Tickets family;
the contracts live in the companion
`HereticalSolutions.WorkerThreads.Tickets.Interfaces` package and both share
the namespace `HereticalSolutions.WorkerThreads.Tickets`. The package carries
no profiler dependency: the source's optional native-profiler instrumentation
was dropped during migration per the owner's decoupling directive
(profiler concerns belong to the profiler modules, not to worker threads),
and the thread still carries its stable "Ticket Worker" name so profilers
show it as a named row. There is no DI binder in the source family; hosts
compose the registry, delegate, event, buffer, and logger directly.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/WorkerThreads.Tickets
```

Builds the package on `net10.0`, runs the authored tests (ticket defaults,
worker allocation/dispose/guard/Synchronize branches, and real-thread
controller lifecycle including the clean cancellation shutdown), inspects
package/provenance, verifies the import hashes against the pinned source
revision, and runs the clean-consumer case over the exact nine-package
first-party closure.

See the [module dossier](../../docs/migration/modules/worker-threads-tickets-core.md).