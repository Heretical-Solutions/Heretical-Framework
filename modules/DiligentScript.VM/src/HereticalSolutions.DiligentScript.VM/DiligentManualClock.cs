namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Host/test-driven clock. Time only moves when you move it.
	/// </summary>
	public sealed class DiligentManualClock : IDiligentClock
	{
		public long NowMs { get; set; }

		public void Advance(long deltaMs)
		{
			NowMs += deltaMs;
		}
	}
}
