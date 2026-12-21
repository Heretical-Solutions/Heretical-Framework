namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// One load-time verification failure. Collected, never thrown one-by-one —
	/// a broken program reports ALL its problems.
	/// </summary>
	public readonly struct DiligentVerificationError
	{
		public DiligentVerificationError(
			int instructionIndex,
			string message)
		{
			InstructionIndex = instructionIndex;

			Message = message;
		}

		/// <summary>-1 for program-level (not instruction-level) errors.</summary>
		public readonly int InstructionIndex;

		public readonly string Message;

		public override string ToString()
			=> InstructionIndex >= 0
				? $"[{InstructionIndex}] {Message}"
				: Message;
	}
}
