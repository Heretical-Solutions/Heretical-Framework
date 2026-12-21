using System;
using System.Collections.Generic;
using System.Threading;

using HereticalSolutions.AssetPipeline.ResourceHandling;

using HereticalSolutions.Logging;

namespace HereticalSolutions.WorkerThreads.Tickets
{
	public class TicketWorkerThreadController<TTicketID, TJobTicket>
		: ITicketWorkerThreadController<TTicketID, TJobTicket>
		where TTicketID : struct

		where TJobTicket : class, IReadOnlyJobTicket<TTicketID>
	
	{
		/// <summary>
		/// Stable name for the worker thread, so profilers show it as a named
		/// row instead of an anonymous thread id.
		/// </summary>
		private const string workerThreadName = "Ticket Worker";

		private readonly IResourceHandleRegistry<TJobTicket, TTicketID>
			jobTicketRegistry;

		private readonly Func<TJobTicket, bool> workerDelegate;

		private readonly List<TJobTicket> ticketsBuffer;

		private readonly ManualResetEventSlim manualResetEvent;

		private readonly ILogger logger;

		private ETicketWorkerThreadState workerThreadState;

		private Thread workerThread;

		private CancellationTokenSource cancellationTokenSource;

		public TicketWorkerThreadController(
			IResourceHandleRegistry<TJobTicket, TTicketID> jobTicketRegistry,
			Func<TJobTicket, bool> workerDelegate,
			List<TJobTicket> ticketsBuffer,
			ManualResetEventSlim manualResetEvent,
			ILogger logger)
		{
			this.jobTicketRegistry = jobTicketRegistry;

			this.workerDelegate = workerDelegate;

			this.ticketsBuffer = ticketsBuffer;

			this.manualResetEvent = manualResetEvent;

			this.logger = logger;

			workerThread = null;

			workerThreadState = ETicketWorkerThreadState.STOPPED;

			cancellationTokenSource = new CancellationTokenSource();

			// manualResetEvent = new ManualResetEventSlim(true);
		}

		#region  IWorkerThreadController

		public ETicketWorkerThreadState WorkerThreadState => workerThreadState;

		public IResourceHandleRegistry<TJobTicket, TTicketID>
			JobTicketRegistry => jobTicketRegistry;

		public void StartWorkerThread()
		{
			if (workerThreadState != ETicketWorkerThreadState.STOPPED)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("WORKER THREAD IS ALREADY RUNNING");

				return;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log("INITIALIZING WORKER THREAD");

			workerThread = new Thread(
				() =>
					WorkLoop(
					cancellationTokenSource.Token));

			// Give the thread a stable name so it shows up as its own row in
			// profilers instead of an anonymous thread id.
			workerThread.Name = workerThreadName;

			// Record the running state BEFORE starting the thread: a worker
			// that finishes its first pass quickly (for example a null
			// delegate) could otherwise publish its terminal state first and
			// have this store overwrite it with PROCESSING_TICKETS.
			workerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

			workerThread.Start();
		}

		public void PauseWorkerThread()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log("PAUSING WORKER THREAD");

			workerThreadState = ETicketWorkerThreadState.IDLE;

			manualResetEvent.Reset();
		}

		public void ResumeWorkerThread()
		{
			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log("RESUMING WORKER THREAD");

			workerThreadState = ETicketWorkerThreadState.PROCESSING_TICKETS;

			manualResetEvent.Set();
		}

		public void StopWorkerThread()
		{
			if (workerThreadState == ETicketWorkerThreadState.STOPPED)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError("WORKER THREAD IS ALREADY STOPPED");

				return;
			}

			// workerThread?.Abort();
			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log("REQUESTING CANCELLATION OF WORKER THREAD");

			cancellationTokenSource?.Cancel();
		}

		#endregion

		private void WorkLoop(
			CancellationToken token)
		{
			while (true)
			{
				if (token.IsCancellationRequested)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.INFO)
						.Log("CANCELLATION TOKEN: CANCELLATION REQUESTED");

					workerThreadState = ETicketWorkerThreadState.STOPPED;

					return;
				}

				if (workerDelegate == null)
				{
					logger
						.Prepare(
							GetType(),
							ESeverity.ERROR)
						.LogError("WORKER DELEGATE IS NULL, CANNOT PROCESS TICKETS");

					workerThreadState = ETicketWorkerThreadState.STOPPED;

					return;
				}

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log("WAITING FOR TICKETS");

				try
				{
					manualResetEvent.Wait(token); // .WaitOne();
				}
				catch (OperationCanceledException)
				{
					// Cancellation was requested while the thread was blocked
					// in the wait. ManualResetEventSlim.Wait throws for that
					// case; letting it escape the thread body would terminate
					// the process, so fall through to the loop-top cancellation
					// check, which performs the shutdown.
				}

				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log("CONTINUING OPERATION");

				switch (workerThreadState)
				{
					case ETicketWorkerThreadState.PROCESSING_TICKETS:

						try
						{
							var allTickets = jobTicketRegistry.AllResources;

							ticketsBuffer.Clear();

							ticketsBuffer.AddRange(
								allTickets);
						}
						catch (System.Exception e)
						{
							logger
								.Prepare(
									GetType(),
									ESeverity.ERROR)
								.LogError($"ERROR: {e.Message}");

							break;
						}

						logger
							.Prepare(
								GetType(),
								ESeverity.INFO)
							.Log($"PROCESSING TICKETS, COUNT: {ticketsBuffer.Count}");

						bool anyTicketPending = false;

						foreach (var ticket in ticketsBuffer)
						{
							if (ticket == null)
							{
								continue;
							}

							if (ticket.Status == EJobTicketStatus.PENDING)
							{
								anyTicketPending = true;

								logger
									.Prepare(
										GetType(),
										ESeverity.INFO)
									.Log($"RESOLVING TICKET {ticket.ID}");

								bool result = workerDelegate.Invoke(
									ticket);

								if (!(ticket is IJobTicket<TTicketID> ticketCasted))
								{
									logger
										.Prepare(
											GetType(),
											ESeverity.ERROR)
										.LogError($"TICKET {ticket.ID} IS NULL, CANNOT SET STATUS");

									continue;
								}

								ticketCasted.Status = result
									? EJobTicketStatus.SUCCESS
									: EJobTicketStatus.FAIL;

								logger
									.Prepare(
										GetType(),
										ESeverity.INFO)
									.Log($"TICKET {ticket.ID} RESOLVED");
							}
						}

						if (!anyTicketPending)
						{
							logger
								.Prepare(
									GetType(),
									ESeverity.INFO)
								.Log("NO TICKETS PENDING, GOING TO SLEEP");

							PauseWorkerThread();
						}

						break;
				}
			}
		}
	}
}
