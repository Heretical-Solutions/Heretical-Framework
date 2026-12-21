namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Time source for timer resumptions. Injected into the machine so tests
	/// and non-Unity hosts can drive time manually; only deltas matter.
	/// </summary>
	public interface IDiligentClock
	{
		long NowMs { get; }
	}
}
