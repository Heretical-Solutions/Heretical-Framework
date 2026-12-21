using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.AssetPipeline.ResourceHandling;
using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Behavior contract tests for the worker-thread tickets interfaces
	/// package. The package is contract-only, so these exercise the contracts
	/// through minimal test-local doubles of the ticket, the worker, the
	/// resource-handle registry, and the worker-thread controller — the same
	/// shapes a host (and the deferred core) supplies. They pin the intended
	/// relationships: a pending ticket advances its id and moves to a terminal
	/// status when disposed, the registry allocates/looks-up/removes tickets by
	/// struct handle, the controller exposes the injected registry and steps
	/// through the worker-thread states, and the read-only ticket view observes
	/// the mutations made through the mutable ticket.
	/// </summary>
	[TestFixture]
	public sealed class TicketContractTests
	{
		[Test]
		public void NewTicketProducesAPendingTicketWithAnAdvancingId()
		{
			TestTicketWorker worker = new TestTicketWorker();

			TestJobTicket first = worker.NewTicket();
			TestJobTicket second = worker.NewTicket();

			Assert.That(first.ID, Is.EqualTo(1));
			Assert.That(first.Status, Is.EqualTo(EJobTicketStatus.PENDING));
			Assert.That(second.ID, Is.EqualTo(2));
			Assert.That(second.Status, Is.EqualTo(EJobTicketStatus.PENDING));
		}

		[Test]
		public void DisposeTicketMarksTheTicketSuccessful()
		{
			TestTicketWorker worker = new TestTicketWorker();

			TestJobTicket ticket = worker.NewTicket();
			worker.DisposeTicket(ticket);

			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));
		}

		[Test]
		public void TheReadOnlyTicketViewObservesTheMutableTicket()
		{
			TestJobTicket ticket = new TestJobTicket { ID = 7, Status = EJobTicketStatus.PENDING };

			IJobTicket<int> mutable = ticket;
			IReadOnlyJobTicket<int> readOnly = ticket;

			mutable.ID = 8;
			mutable.Status = EJobTicketStatus.SUCCESS;

			Assert.That(readOnly.ID, Is.EqualTo(8));
			Assert.That(readOnly.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));
		}

		[Test]
		public void TheRegistryAllocatesLooksUpAndRemovesTickets()
		{
			TestTicketRegistry registry = new TestTicketRegistry();

			Assert.That(registry.TryAllocate(out int handle, out TestJobTicket allocated), Is.True);
			Assert.That(handle, Is.EqualTo(1));
			Assert.That(allocated.Status, Is.EqualTo(EJobTicketStatus.PENDING));
			Assert.That(registry.Has(handle), Is.True);
			Assert.That(ReferenceEquals(registry.Get(handle), allocated), Is.True);

			Assert.That(registry.TryRemove(handle), Is.True);
			Assert.That(registry.Has(handle), Is.False);
		}

		[Test]
		public void TheRegistryTryGetReturnsFalseForAMissingHandle()
		{
			TestTicketRegistry registry = new TestTicketRegistry();

			Assert.That(registry.TryGet(999, out TestJobTicket missing), Is.False);
			Assert.That(missing, Is.Null);
		}

		[Test]
		public void TheControllerTransitionsThroughTheWorkerThreadStates()
		{
			TestController controller = new TestController(new TestTicketRegistry());

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.STOPPED));

			controller.StartWorkerThread();
			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.PROCESSING_TICKETS));

			controller.PauseWorkerThread();
			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.IDLE));

			controller.ResumeWorkerThread();
			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.PROCESSING_TICKETS));

			controller.StopWorkerThread();
			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.STOPPED));
		}

		[Test]
		public void TheControllerExposesTheInjectedRegistry()
		{
			TestTicketRegistry registry = new TestTicketRegistry();

			TestController controller = new TestController(registry);

			Assert.That(ReferenceEquals(controller.JobTicketRegistry, registry), Is.True);
		}

		[Test]
		public void WorkerTicketsComposeIntoTheControllerRegistry()
		{
			TestTicketWorker worker = new TestTicketWorker();
			TestTicketRegistry registry = new TestTicketRegistry();
			TestController controller = new TestController(registry);

			TestJobTicket ticket = worker.NewTicket();

			Assert.That(registry.TryAllocate(out int handle, out TestJobTicket registered), Is.True);

			controller.StartWorkerThread();
			worker.DisposeTicket(ticket);
			worker.DisposeTicket(registered);
			controller.StopWorkerThread();

			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));
			Assert.That(registered.Status, Is.EqualTo(EJobTicketStatus.SUCCESS));
			Assert.That(registry.AllHandles.ToArray(), Is.EqualTo(new[] { handle }));
			Assert.That(registry.AllResources.ToArray(), Is.EqualTo(new[] { registered }));
		}

		private sealed class TestJobTicket : IJobTicket<int>
		{
			public int ID { get; set; }

			public EJobTicketStatus Status { get; set; }
		}

		private sealed class TestTicketWorker : ITicketWorker<int, TestJobTicket>
		{
			private int nextTicketId;

			public TestJobTicket NewTicket()
			{
				nextTicketId += 1;

				return new TestJobTicket
				{
					ID = nextTicketId,
					Status = EJobTicketStatus.PENDING,
				};
			}

			public void DisposeTicket(TestJobTicket jobTicket)
			{
				jobTicket.Status = EJobTicketStatus.SUCCESS;
			}
		}

		private sealed class TestTicketRegistry : IResourceHandleRegistry<TestJobTicket, int>
		{
			private readonly Dictionary<int, TestJobTicket> entries = new Dictionary<int, TestJobTicket>();

			private int nextHandle;

			public bool Has(int handle)
			{
				return entries.ContainsKey(handle);
			}

			public TestJobTicket Get(int handle)
			{
				return entries[handle];
			}

			public bool TryGet(int handle, out TestJobTicket resource)
			{
				return entries.TryGetValue(handle, out resource);
			}

			public bool TryAllocate(out int handle, out TestJobTicket resource)
			{
				nextHandle += 1;
				handle = nextHandle;
				resource = new TestJobTicket
				{
					ID = handle,
					Status = EJobTicketStatus.PENDING,
				};
				entries.Add(handle, resource);

				return true;
			}

			public void Remove(int handle)
			{
				entries.Remove(handle);
			}

			public bool TryRemove(int handle)
			{
				return entries.Remove(handle);
			}

			public IEnumerable<int> AllHandles
			{
				get { return entries.Keys; }
			}

			public IEnumerable<TestJobTicket> AllResources
			{
				get { return entries.Values; }
			}
		}

		private sealed class TestController : ITicketWorkerThreadController<int, TestJobTicket>
		{
			public ETicketWorkerThreadState WorkerThreadState { get; private set; }

			public IResourceHandleRegistry<TestJobTicket, int> JobTicketRegistry { get; }

			public TestController(IResourceHandleRegistry<TestJobTicket, int> jobTicketRegistry)
			{
				JobTicketRegistry = jobTicketRegistry;
				WorkerThreadState = ETicketWorkerThreadState.STOPPED;
			}

			public void StartWorkerThread()
			{
				WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;
			}

			public void PauseWorkerThread()
			{
				WorkerThreadState = ETicketWorkerThreadState.IDLE;
			}

			public void ResumeWorkerThread()
			{
				WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;
			}

			public void StopWorkerThread()
			{
				WorkerThreadState = ETicketWorkerThreadState.STOPPED;
			}
		}
	}
}