namespace HereticalSolutions.WorkerThreads.Tickets
{
	public interface ITicketWorker<TTicketID, TJobTicket>
		where TTicketID : struct
		where TJobTicket : class, IReadOnlyJobTicket<TTicketID>
	{
		TJobTicket NewTicket();

		void DisposeTicket(
			TJobTicket jobTicket);
	}
}
