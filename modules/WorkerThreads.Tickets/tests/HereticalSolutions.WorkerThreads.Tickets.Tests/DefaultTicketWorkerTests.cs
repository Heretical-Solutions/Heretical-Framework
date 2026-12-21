using System;
using System.Collections.Generic;
using System.Linq;

using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Tests for <see cref="DefaultTicketWorker{TTicketID, TJobTicket}"/>:
	/// allocation and activation of registered tickets, disposal with registry
	/// removal and field reset, the not-registered and wrong-ticket-type guard
	/// paths, the five Synchronize branches over the worker-thread state, and
	/// the Dispose orchestration. The controller and registry are test-local
	/// doubles so the branches are driven deterministically.
	/// </summary>
	[TestFixture]
	public sealed class DefaultTicketWorkerTests
	{
		private RecordingLogger logger;

		[SetUp]
		public void SetUp()
		{
			logger = new RecordingLogger();
		}

		private DefaultTicketWorker<int, TestTicket> CreateWorker(
			TestTicketRegistry<TestTicket> registry,
			out TestTicketWorkerThreadController<TestTicket> controller,
			List<TestTicket> ticketBuffer = null)
		{
			controller = new TestTicketWorkerThreadController<TestTicket>(registry);

			return new DefaultTicketWorker<int, TestTicket>(
				controller,
				ticketBuffer ?? new List<TestTicket>(),
				logger);
		}

		private static TestTicket AllocatePending(
			TestTicketRegistry<TestTicket> registry)
		{
			registry.TryAllocate(out int handle, out TestTicket ticket);

			ticket.ID = handle;
			ticket.Status = EJobTicketStatus.PENDING;

			return ticket;
		}

		[Test]
		public void NewTicketAllocatesAndActivatesARegisteredTicket()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			TestTicket ticket = worker.NewTicket();

			Assert.That(ticket.ID, Is.EqualTo(1));
			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.PENDING));
			Assert.That(registry.Has(ticket.ID), Is.True);
			Assert.That(ReferenceEquals(registry.Get(ticket.ID), ticket), Is.True);
			Assert.That(controller.StartCount, Is.EqualTo(0));
		}

		[Test]
		public void NewTicketThrowsWhenAllocatedTicketIsNotAMutableJobTicket()
		{
			TestTicketRegistry<TestReadOnlyTicket> registry =
				new TestTicketRegistry<TestReadOnlyTicket>(
					handle => new TestReadOnlyTicket(handle, EJobTicketStatus.NONE));

			TestTicketWorkerThreadController<TestReadOnlyTicket> controller =
				new TestTicketWorkerThreadController<TestReadOnlyTicket>(registry);

			DefaultTicketWorker<int, TestReadOnlyTicket> worker =
				new DefaultTicketWorker<int, TestReadOnlyTicket>(
					controller,
					new List<TestReadOnlyTicket>(),
					logger);

			Assert.Throws<InvalidCastException>(() => worker.NewTicket());
		}

		[Test]
		public void DisposeTicketRemovesTheTicketAndResetsItsFields()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			TestTicket ticket = worker.NewTicket();

			worker.DisposeTicket(ticket);

			Assert.That(registry.Has(ticket.ID), Is.False);
			Assert.That(ticket.ID, Is.EqualTo(default(int)));
			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.NONE));
		}

		[Test]
		public void DisposeTicketLogsAnErrorAndKeepsTheTicketWhenItIsNotRegistered()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			TestTicket ticket = new TestTicket
			{
				ID = 999,
				Status = EJobTicketStatus.PENDING,
			};

			Assert.DoesNotThrow(() => worker.DisposeTicket(ticket));

			Assert.That(
				logger.Entries.Any(entry => entry.Contains("IS NOT IN REGISTRY")),
				Is.True);

			Assert.That(ticket.ID, Is.EqualTo(999));
			Assert.That(ticket.Status, Is.EqualTo(EJobTicketStatus.PENDING));
			Assert.That(registry.AllResources.Count(), Is.EqualTo(0));
		}

		[Test]
		public void DisposeTicketThrowsWhenTheTicketIsNotAMutableJobTicket()
		{
			TestTicketRegistry<TestReadOnlyTicket> registry =
				new TestTicketRegistry<TestReadOnlyTicket>(
					handle => new TestReadOnlyTicket(handle, EJobTicketStatus.PENDING));

			registry.TryAllocate(out int handle, out TestReadOnlyTicket ticket);

			TestTicketWorkerThreadController<TestReadOnlyTicket> controller =
				new TestTicketWorkerThreadController<TestReadOnlyTicket>(registry);

			DefaultTicketWorker<int, TestReadOnlyTicket> worker =
				new DefaultTicketWorker<int, TestReadOnlyTicket>(
					controller,
					new List<TestReadOnlyTicket>(),
					logger);

			Assert.Throws<InvalidCastException>(() => worker.DisposeTicket(ticket));
		}

		[Test]
		public void SynchronizeStartsAStoppedWorkerThread()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			controller.WorkerThreadState = ETicketWorkerThreadState.STOPPED;

			worker.Synchronize();

			Assert.That(controller.StartCount, Is.EqualTo(1));
			Assert.That(controller.ResumeCount, Is.EqualTo(0));
		}

		[Test]
		public void SynchronizeResumesAnIdleWorkerThreadWhenATicketIsPending()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			AllocatePending(registry);

			List<TestTicket> ticketBuffer = new List<TestTicket>();

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller, ticketBuffer);

			controller.WorkerThreadState = ETicketWorkerThreadState.IDLE;

			worker.Synchronize();

			Assert.That(ticketBuffer.Count, Is.EqualTo(1));
			Assert.That(controller.ResumeCount, Is.EqualTo(1));
			Assert.That(controller.StartCount, Is.EqualTo(0));
		}

		[Test]
		public void SynchronizeDoesNothingWhenTheWorkerIsIdleWithNoPendingTickets()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			TestTicket ticket = AllocatePending(registry);
			ticket.Status = EJobTicketStatus.SUCCESS;

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			controller.WorkerThreadState = ETicketWorkerThreadState.IDLE;

			worker.Synchronize();

			Assert.That(controller.ResumeCount, Is.EqualTo(0));
			Assert.That(controller.StartCount, Is.EqualTo(0));
		}

		[Test]
		public void SynchronizeDoesNothingWhenTheWorkerIsAlreadyProcessing()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			AllocatePending(registry);

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			controller.WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

			worker.Synchronize();

			Assert.That(controller.StartCount, Is.EqualTo(0));
			Assert.That(controller.ResumeCount, Is.EqualTo(0));
			Assert.That(controller.PauseCount, Is.EqualTo(0));
		}

		[Test]
		public void SynchronizeLogsAnErrorAndSkipsResumingWhenTheRegistryCopyFails()
		{
			ThrowingTicketRegistry registry = new ThrowingTicketRegistry();

			TestTicketWorkerThreadController<TestTicket> controller =
				new TestTicketWorkerThreadController<TestTicket>(registry);

			DefaultTicketWorker<int, TestTicket> worker =
				new DefaultTicketWorker<int, TestTicket>(
					controller,
					new List<TestTicket>(),
					logger);

			controller.WorkerThreadState = ETicketWorkerThreadState.IDLE;

			Assert.DoesNotThrow(() => worker.Synchronize());

			Assert.That(controller.ResumeCount, Is.EqualTo(0));
			Assert.That(
				logger.Entries.Any(entry => entry.Contains("REGISTRY UNAVAILABLE")),
				Is.True);
		}

		[Test]
		public void DisposeStopsAndResumesTheWorkerThread()
		{
			TestTicketRegistry<TestTicket> registry =
				new TestTicketRegistry<TestTicket>(handle => new TestTicket());

			DefaultTicketWorker<int, TestTicket> worker =
				CreateWorker(registry, out TestTicketWorkerThreadController<TestTicket> controller);

			controller.WorkerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

			worker.Dispose();

			Assert.That(controller.StopCount, Is.EqualTo(1));
			Assert.That(controller.ResumeCount, Is.EqualTo(1));
		}
	}
}