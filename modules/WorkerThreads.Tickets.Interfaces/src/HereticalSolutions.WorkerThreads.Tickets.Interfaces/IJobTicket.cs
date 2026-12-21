namespace HereticalSolutions.WorkerThreads.Tickets
{
	public interface IJobTicket<TTicketID>
		: IReadOnlyJobTicket<TTicketID>
		where TTicketID : struct
	
	{
		new TTicketID ID { get; set; }

		new EJobTicketStatus Status { get; set; }
	}
}
