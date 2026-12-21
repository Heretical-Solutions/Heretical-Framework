using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

using HereticalSolutions.WorkerThreads.Tickets;

using NUnit.Framework;

namespace HereticalSolutions.WorkerThreads.Tickets.Tests
{
	/// <summary>
	/// Real-thread tests for <see cref="TicketWorkerThreadController{TTicketID, TJobTicket}"/>:
	/// the lifecycle state machine, pending-ticket resolution on the worker
	/// thread, self-pause when nothing is pending, resume processing, the
	/// guard paths (double start, stop when stopped, null delegate), and the
	/// cancellation shutdown — including the clean shutdown of a thread
	/// blocked in the manual-reset wait, which the source leaked as an
	/// unhandled OperationCanceledException (see the module dossier).
	/// </summary>
	[TestFixture]
	public sealed class TicketWorkerThreadControllerTests
	{
		private RecordingLogger logger;

		private TestTicketRegistry<TestTicket> registry;

		private ManualResetEventSlim manualResetEvent;

		private ManualResetEventSlim delegateGate;

		private List<int> resolvedIds;

		private object resolvedIdsGate;

		private TicketWorkerThreadController<int, TestTicket> controller;

		private bool started;

		[SetUp]
		public void SetUp()
		{
			logger = new RecordingLogger();
			registry = new TestTicketRegistry<TestTicket>(handle => new TestTicket());
			manualResetEvent = new ManualResetEventSlim(true);
			delegateGate = new ManualResetEventSlim(false);
			resolvedIds = new List<int>();
			resolvedIdsGate = new object();
		}

		[TearDown]
		public void TearDown()
		{
			delegateGate.Set();

			if (!started || controller == null)
			{
				return;
			}

			controller.StopWorkerThread();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.STOPPED,
				"the worker thread must shut down after cancellation.");
		}

		private Func<TestTicket, bool> RecordingDelegate()
		{
			return ticket =>
			{
				lock (resolvedIdsGate)
				{
					resolvedIds.Add(ticket.ID);
				}

				return ticket.ID == 1;
			};
		}

		private TestTicket AllocatePending()
		{
			registry.TryAllocate(out int handle, out TestTicket ticket);

			ticket.ID = handle;
			ticket.Status = EJobTicketStatus.PENDING;

			return ticket;
		}

		private TicketWorkerThreadController<int, TestTicket> CreateController(
			Func<TestTicket, bool> workerDelegate = null)
		{
			return new TicketWorkerThreadController<int, TestTicket>(
				registry,
				workerDelegate ?? RecordingDelegate(),
				new List<TestTicket>(),
				manualResetEvent,
				logger);
		}

		private void StartAndRemember()
		{
			controller = CreateController();
			started = true;
			controller.StartWorkerThread();
		}

		[Test]
		public void InitialStateIsStopped()
		{
			controller = CreateController();

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.STOPPED));
			Assert.That(ReferenceEquals(controller.JobTicketRegistry, registry), Is.True);
		}

		[Test]
		public void StartProcessesPendingTicketsToTerminalStatuses()
		{
			TestTicket first = AllocatePending();
			TestTicket second = AllocatePending();

			StartAndRemember();

			TestTiming.WaitUntil(
				() => first.Status == EJobTicketStatus.SUCCESS
					&& second.Status == EJobTicketStatus.FAIL,
				"the worker thread must resolve pending tickets to SUCCESS/FAIL per the delegate result.");

			lock (resolvedIdsGate)
			{
				Assert.That(resolvedIds.OrderBy(id => id).ToArray(), Is.EqualTo(new[] { 1, 2 }));
			}
		}

		[Test]
		public void StartTwiceLogsAnErrorWithoutRestarting()
		{
			StartAndRemember();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must reach its quiescent idle state first.");

			controller.StartWorkerThread();

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.IDLE));
			Assert.That(
				logger.Entries.Any(entry => entry.Contains("WORKER THREAD IS ALREADY RUNNING")),
				Is.True);
		}

		[Test]
		public void WorkerThreadPausesItselfWhenNothingIsPending()
		{
			StartAndRemember();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must pause itself when no tickets are pending.");
		}

		[Test]
		public void ResumeProcessesNewlyPendingTickets()
		{
			StartAndRemember();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must pause itself when no tickets are pending.");

			TestTicket ticket = AllocatePending();

			controller.ResumeWorkerThread();

			TestTiming.WaitUntil(
				() => ticket.Status == EJobTicketStatus.SUCCESS,
				"resuming must process the newly pending ticket.");

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must pause itself again after the resumed pass.");
		}

		[Test]
		public void PauseAndResumeStepTheWorkerThreadState()
		{
			TestTicket ticket = AllocatePending();

			controller = new TicketWorkerThreadController<int, TestTicket>(
				registry,
				blocked =>
				{
					delegateGate.Wait();

					return true;
				},
				new List<TestTicket>(),
				manualResetEvent,
				logger);
			started = true;

			controller.StartWorkerThread();

			// The worker thread blocks inside the delegate, so it cannot
			// self-pause and the pause/resume state assertions are race-free.
			controller.PauseWorkerThread();

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.IDLE));

			controller.ResumeWorkerThread();

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.PROCESSING_TICKETS));

			delegateGate.Set();

			TestTiming.WaitUntil(
				() => ticket.Status == EJobTicketStatus.SUCCESS,
				"releasing the delegate must let the pending ticket resolve.");
		}

		[Test]
		public void StopShutsDownACleanBlockedThread()
		{
			StartAndRemember();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must reach its idle wait before the stop test.");

			controller.StopWorkerThread();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.STOPPED,
				"a cancelled blocked wait must shut the thread down cleanly instead of crashing the process.");

			Assert.That(
				logger.Entries.Any(entry => entry.Contains("CANCELLATION TOKEN: CANCELLATION REQUESTED")),
				Is.True);
		}

		[Test]
		public void StopAfterResumeMirrorsTheDisposePattern()
		{
			StartAndRemember();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.IDLE,
				"the worker thread must reach its idle wait before the stop test.");

			controller.StopWorkerThread();
			controller.ResumeWorkerThread();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.STOPPED,
				"the source Dispose pattern (stop followed by resume) must shut the thread down cleanly.");
		}

		[Test]
		public void StopWhenStoppedLogsAnError()
		{
			controller = CreateController();

			controller.StopWorkerThread();

			Assert.That(controller.WorkerThreadState, Is.EqualTo(ETicketWorkerThreadState.STOPPED));
			Assert.That(
				logger.Entries.Any(entry => entry.Contains("WORKER THREAD IS ALREADY STOPPED")),
				Is.True);
		}

		[Test]
		public void NullWorkerDelegateStopsTheThreadWithAnError()
		{
			controller = new TicketWorkerThreadController<int, TestTicket>(
				registry,
				null,
				new List<TestTicket>(),
				manualResetEvent,
				logger);
			started = true;

			controller.StartWorkerThread();

			TestTiming.WaitUntil(
				() => controller.WorkerThreadState == ETicketWorkerThreadState.STOPPED,
				"a null worker delegate must stop the thread with an error.");

			Assert.That(
				logger.Entries.Any(entry => entry.Contains("WORKER DELEGATE IS NULL")),
				Is.True);
		}
	}
}