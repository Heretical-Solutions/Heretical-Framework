namespace HereticalSolutions.WorkerThreads.Tickets
{
	public class DefaultJobTicket<TTicketID>
		: IJobTicket<TTicketID>
		where TTicketID : struct
	
	{
		public DefaultJobTicket()
		{
			ID = default;

			Status = EJobTicketStatus.NONE;
		}

		#region IJobTicket

		public TTicketID ID { get; set; }

		public EJobTicketStatus Status { get; set; }

		#endregion
	}
}
