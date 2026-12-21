namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A suspension's completion logic. One instance per suspended fiber.
	/// <see cref="Poll"/> is checked at tick start (cheap, no allocations);
	/// <see cref="Complete"/> runs once right before the fiber resumes
	/// (e.g. writes event payloads into the fiber's frame).
	/// </summary>
	public interface IDiligentResumption
	{
		/// <summary>The fiber state this resumption represents.</summary>
		EDiligentFiberState SuspensionState { get; }

		/// <summary>True when the suspension can complete.</summary>
		bool Poll(IDiligentClock clock, DiligentFiber fiber);

		/// <summary>Called once on completion, before the fiber resumes.</summary>
		void Complete(DiligentFiber fiber, DiligentExecutionContext context);
	}
}
