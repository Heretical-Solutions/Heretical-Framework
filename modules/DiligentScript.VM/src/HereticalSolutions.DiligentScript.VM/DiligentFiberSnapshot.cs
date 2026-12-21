namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A read-only snapshot of one fiber for debugging/inspection.
	/// </summary>
	public readonly struct DiligentFiberSnapshot
	{
		public DiligentFiberSnapshot(
			int fiberId,
			EDiligentFiberState state,
			int pc,
			string instruction,
			string location,
			int frameCount)
		{
			FiberId = fiberId;

			State = state;

			PC = pc;

			Instruction = instruction;

			Location = location;

			FrameCount = frameCount;
		}

		public int FiberId { get; }

		public EDiligentFiberState State { get; }

		public int PC { get; }

		/// <summary>Disassembled current instruction (or null).</summary>
		public string Instruction { get; }

		/// <summary>Source location from the debug map (or null).</summary>
		public string Location { get; }

		public int FrameCount { get; }

		public override string ToString()
			=> $"fiber {FiberId} [{State}] pc={PC} {Instruction} {(Location != null ? $"({Location})" : "")}";
	}
}
