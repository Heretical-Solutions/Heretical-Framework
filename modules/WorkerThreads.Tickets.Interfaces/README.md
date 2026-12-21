# HereticalSolutions.WorkerThreads.Tickets.Interfaces

Engine-independent contracts for the Heretical Framework worker-thread ticket
family: the job-ticket and read-only ticket contracts, the ticket-worker
contract, the worker-thread controller contract over the resource-handle
registry, and the ticket status / worker-thread state enums — the contract
surface the deferred `WorkerThreads.Tickets` core binds to.

## Package

- Package ID: `HereticalSolutions.WorkerThreads.Tickets.Interfaces`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target frameworks: `net10.0`
- Runtime dependencies: `HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces`
  (the `IResourceHandleRegistry<TResource, THandle>` contract the worker-thread
  controller exposes); otherwise BCL only
- License: MIT (first-party code)

Contains the source `Worker threads.Tickets.Interfaces` folder (6 `.cs` files at
the pinned revision), landed flat and byte-identical: `EJobTicketStatus`
(`NONE`/`PENDING`/`SUCCESS`/`FAIL`), `ETicketWorkerThreadState`
(`STOPPED`/`IDLE`/`PROCESSING_TICKETS`), `IReadOnlyJobTicket<TTicketID>`,
`IJobTicket<TTicketID>` (the mutable ticket that re-hides `ID` and `Status`),
`ITicketWorker<TTicketID, TJobTicket>` (`NewTicket`/`DisposeTicket`), and
`ITicketWorkerThreadController<TTicketID, TJobTicket>` (worker-thread state, the
`IResourceHandleRegistry<TJobTicket, TTicketID>` job-ticket registry, and
start/pause/resume/stop). It does not contain the core implementation
(`Worker threads.Tickets` — a separate later candidate whose controller consumes
the unmigrated native `Profiling.Backends.Tracy` family), any `.meta` sidecars,
or any Unity-facing code (the source folder has none).

The source namespace `HereticalSolutions.WorkerThreads.Tickets` carries no
generation suffix, so per D-015 it is preserved verbatim; the source ships no XML
documentation, so D-049 has nothing to rewrite and the files land with source
hash == target hash (see the dossier).

## Example

The contracts carry no logic; a host supplies a struct ticket id, a class job
ticket, a worker, and a controller over the landed resource-handle registry. A
minimal in-memory sketch (the shape the authored tests and the clean consumer
exercise):

```csharp
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.ResourceHandling;
using HereticalSolutions.WorkerThreads.Tickets;

public sealed class JobTicket : IJobTicket<int>
{
    public int ID { get; set; }
    public EJobTicketStatus Status { get; set; }
}

public sealed class TicketWorker : ITicketWorker<int, JobTicket>
{
    private int next;

    public JobTicket NewTicket() =>
        new JobTicket { ID = ++next, Status = EJobTicketStatus.PENDING };

    public void DisposeTicket(JobTicket jobTicket) =>
        jobTicket.Status = EJobTicketStatus.SUCCESS;
}

// A controller exposes the worker-thread state and a registry that tracks the
// live tickets by their struct id.
public sealed class Controller : ITicketWorkerThreadController<int, JobTicket>
{
    public ETicketWorkerThreadState WorkerThreadState { get; private set; }
        = ETicketWorkerThreadState.STOPPED;

    public IResourceHandleRegistry<JobTicket, int> JobTicketRegistry { get; }

    public Controller(IResourceHandleRegistry<JobTicket, int> registry) =>
        JobTicketRegistry = registry;

    public void StartWorkerThread() =>
        WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

    public void PauseWorkerThread() =>
        WorkerThreadState = ETicketWorkerThreadState.IDLE;

    public void ResumeWorkerThread() =>
        WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

    public void StopWorkerThread() =>
        WorkerThreadState = ETicketWorkerThreadState.STOPPED;
}
```

`IResourceHandleRegistry<JobTicket, int>` is the landed
`HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces` contract
(`TryAllocate`/`Get`/`TryRemove`/`AllHandles`/`AllResources`); this package only
references it, it does not reimplement it.

## Scope

This package is the contracts boundary of the WorkerThreads.Tickets family
(D-026/D-027): the source interfaces folder is imported as its own top-level
module, and the future core (`HereticalSolutions.WorkerThreads.Tickets`) will
reference it. The package is contract-only — no concrete implementation of any
contract lives here (pinned by the authored contract-shape tests). There is no DI
binder in the source family (D-017 binder-less). The batch-8 `AssetPipeline`
Runtime import re-audited its carried `IWorkScheduler` seam and found it fully
landed independently of this family (no `Worker threads.Tickets` dependency);
this module is the standalone contracts half of the ticket family, not a Runtime
prerequisite.

## Verification

Run from the product repository root:

```sh
python3 eng/verify-module.py modules/WorkerThreads.Tickets.Interfaces
```

Builds the package on `net10.0`, runs the authored contract tests (reflection
contract-shape pins plus behavior contracts exercised through test-local doubles),
inspects package/provenance, verifies the import hashes against the pinned source
revision, and runs the clean-consumer case (the exact two-package first-party
closure: this package + `HereticalSolutions.AssetPipeline.ResourceHandling.Interfaces`).

See the [module dossier](../../docs/migration/modules/worker-threads-tickets-interfaces.md).