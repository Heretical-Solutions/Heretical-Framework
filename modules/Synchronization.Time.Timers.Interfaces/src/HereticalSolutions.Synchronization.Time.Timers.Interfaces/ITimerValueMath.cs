namespace HereticalSolutions.Synchronization.Time.Timers
{
	/// <summary>
	/// Arithmetic policy that allows the timer core to be written once per value
	/// domain (float seconds, uint ticks).
	/// </summary>
	/// <remarks>
	/// Implementations are stateless singletons. No clamping or underflow checks are
	/// performed — callers own the semantics.
	/// </remarks>
	/// <typeparam name="TValue">The time value type.</typeparam>
	public interface ITimerValueMath<TValue>
	{
		TValue Zero { get; }

		TValue Add(
			TValue lhs,
			TValue rhs);

		TValue Subtract(
			TValue lhs,
			TValue rhs);

		bool GreaterThan(
			TValue lhs,
			TValue rhs);

		bool GreaterOrEqual(
			TValue lhs,
			TValue rhs);

		/// <summary>
		/// clamp01(elapsed / duration), or 0 when duration is zero/negative.
		/// </summary>
		float ProgressNormal(
			TValue elapsed,
			TValue duration);
	}
}
