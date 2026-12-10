namespace HereticalSolutions.ObjectPools.Decorators.Timers
{
	/// <summary>
	/// A pop argument carrying the auto-return duration (seconds). A negative
	/// duration disables the timer for that pop.
	/// </summary>
	public sealed class DurationArgument
		: IPoolPopArgument
	{
		/// <summary>The auto-return duration in seconds. Negative = no timer.</summary>
		public float Duration;
	}
}
