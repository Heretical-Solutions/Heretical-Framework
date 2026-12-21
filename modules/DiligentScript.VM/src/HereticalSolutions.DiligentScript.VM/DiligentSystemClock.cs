using System.Diagnostics;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Monotonic wall clock (Stopwatch). The absolute origin is arbitrary —
	/// only deltas are meaningful. Default clock for machines.
	/// </summary>
	public sealed class DiligentSystemClock : IDiligentClock
	{
		public static readonly DiligentSystemClock Instance = new DiligentSystemClock();

		private static readonly double ticksToMs = 1000.0 / Stopwatch.Frequency;

		private DiligentSystemClock()
		{
		}

		public long NowMs => (long)(Stopwatch.GetTimestamp() * ticksToMs);
	}
}
