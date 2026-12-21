using System;
using System.Collections.Generic;
using HereticalSolutions.Logging;
using HereticalSolutions.Synchronization;

namespace HereticalSolutions.WorkerThreads.Tickets
{
	public class DefaultTicketWorker<TTicketID, TJobTicket>
		: ITicketWorker<TTicketID, TJobTicket>,
		  ISynchronizable,
		  IDisposable
		where TTicketID : struct

		where TJobTicket : class, IReadOnlyJobTicket<TTicketID>
	
	{
		protected readonly ITicketWorkerThreadController<TTicketID, TJobTicket>
			workerThreadController;

		protected readonly List<TJobTicket> ticketBuffer;

		protected readonly ILogger logger;

		public DefaultTicketWorker(
			ITicketWorkerThreadController<TTicketID, TJobTicket> workerThreadController,
			List<TJobTicket> ticketBuffer,
			ILogger logger)
		{
			this.workerThreadController = workerThreadController;

			this.ticketBuffer = ticketBuffer;

			this.logger = logger;
		}

		#region IWorker

		public virtual TJobTicket NewTicket()
		{
			workerThreadController
				.JobTicketRegistry
				.TryAllocate(
					out var handle,
					out var jobTicket);

			if (!(jobTicket is IJobTicket<TTicketID> ticketCasted))
			{
				throw new InvalidCastException(
					logger.TryFormatException(
						GetType(),
						$"JOB TICKET {jobTicket} IS NOT OF TYPE {typeof(TTicketID).Name}"));
			}

			ticketCasted.ID = handle;

			ticketCasted.Status = EJobTicketStatus.PENDING;

			return jobTicket;
		}

		public virtual void DisposeTicket(
			TJobTicket jobTicket)
		{
			if (!workerThreadController
				.JobTicketRegistry
				.Has(
				jobTicket.ID))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"JOB TICKET {jobTicket} IS NOT IN REGISTRY, CANNOT DISPOSE");

				return;
			}

			if (!(jobTicket is IJobTicket<TTicketID> ticketCasted))
			{
				throw new InvalidCastException(
					logger.TryFormatException(
						GetType(),
						$"JOB TICKET {jobTicket} IS NOT OF TYPE {typeof(TTicketID).Name}"));
			}

			var ticketID = jobTicket.ID;

			ticketCasted.ID = default(TTicketID);

			ticketCasted.Status = EJobTicketStatus.NONE;

			if (!workerThreadController
				.JobTicketRegistry
				.TryRemove(
				ticketID))
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"FAILED TO REMOVE JOB TICKET {ticketID} FROM REGISTRY");
			}
		}

		#endregion

		#region ISynchronizable

		public virtual void Synchronize()
		{
			if (StartSleepingWorker())
			{
				return;
			}

			if (StartIdlingWorkerIfAnyTicketsPending())
			{
				return;
			}
		}

		#endregion

		protected bool StartSleepingWorker()
		{
			if (workerThreadController.WorkerThreadState ==
				ETicketWorkerThreadState.STOPPED)
			{
				workerThreadController.StartWorkerThread();

				return true;
			}

			return false;
		}

		protected bool StartIdlingWorkerIfAnyTicketsPending()
		{
			if (workerThreadController.WorkerThreadState !=
				ETicketWorkerThreadState.IDLE)
			{
				return false;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log("WORKER THREAD IS SLEEPING, CHECKING FOR PENDING TICKETS");

			try
			{
				var allTickets = workerThreadController
					.JobTicketRegistry
					.AllResources;

				ticketBuffer.Clear();

				ticketBuffer.AddRange(
					allTickets);
			}
			catch (System.Exception e)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError($"ERROR: {e.Message}");

				return false;
			}

			logger
				.Prepare(
					GetType(),
					ESeverity.INFO)
				.Log($"COPIED TICKETS, COUNT: {ticketBuffer.Count}");

			bool anyTicketPending = false;

			foreach (var ticket in ticketBuffer)
			{
				if (ticket == null)
				{
					continue;
				}

				if (ticket.Status == EJobTicketStatus.PENDING)
				{
					anyTicketPending = true;

					break;
				}
			}

			if (anyTicketPending)
			{
				logger
					.Prepare(
						GetType(),
						ESeverity.INFO)
					.Log("PENDING TICKETS DETECTED, RESUMING THREAD OPERATION");

				workerThreadController.ResumeWorkerThread();

				return true;
			}

			return false;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			workerThreadController.StopWorkerThread();

			workerThreadController.ResumeWorkerThread(); // ???
		}
	}
}
