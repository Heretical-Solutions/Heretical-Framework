namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A registered `on` handler: when the event fires, a fiber is spawned at
	/// <see cref="Address"/> with the payload as frame args.
	/// </summary>
	public readonly struct DiligentEventHandler
	{
		public DiligentEventHandler(int address, int arity)
		{
			Address = address;

			Arity = arity;
		}

		public int Address { get; }

		public int Arity { get; }
	}
}
