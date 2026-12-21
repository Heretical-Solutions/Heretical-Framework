namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// One queued event signal in a process mailbox (struct — pooled queue,
	/// no per-signal allocation).
	/// </summary>
	public struct DiligentEventSignal
	{
		public int EventId;

		public DiligentEventPayload Payload;

		public DiligentEventSignal(int eventId, in DiligentEventPayload payload)
		{
			EventId = eventId;

			Payload = payload;
		}
	}
}
