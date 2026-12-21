namespace HereticalSolutions.WorkerThreads.Tickets
{
	public interface IReadOnlyJobTicket<TTicketID>
		where TTicketID : struct
	{
		TTicketID ID { get; }

		EJobTicketStatus Status { get; }
	}
}
