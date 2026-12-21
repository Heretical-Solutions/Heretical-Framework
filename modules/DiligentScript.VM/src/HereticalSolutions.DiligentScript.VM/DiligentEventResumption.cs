namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Suspension behind `await SomeEvent`: completes when the event's signal
	/// arrives in the process mailbox. The payload is written into the fiber's
	/// destination slots on completion.
	/// </summary>
	public sealed class DiligentEventResumption : IDiligentResumption
	{
		private readonly int destinationSlotBase;

		private readonly int arity;

		private DiligentEventPayload payload;

		public DiligentEventResumption(
			int eventId,
			int destinationSlotBase,
			int arity)
		{
			EventId = eventId;

			this.destinationSlotBase = destinationSlotBase;

			this.arity = arity;
		}

		public int EventId { get; }

		public bool Received { get; private set; }

		/// <summary>Deliver a signal (mailbox drain, owner thread only).</summary>
		public void Signal(in DiligentEventPayload payload)
		{
			this.payload = payload;

			Received = true;
		}

		#region IDiligentResumption

		public EDiligentFiberState SuspensionState => EDiligentFiberState.SuspendedEvent;

		public bool Poll(IDiligentClock clock, DiligentFiber fiber) => Received;

		public void Complete(DiligentFiber fiber, DiligentExecutionContext context)
		{
			var slots = fiber.CurrentSlots;

			for (int a = 0; a < arity; a++)
				slots[destinationSlotBase + a] = payload[a];
		}

		#endregion
	}
}
