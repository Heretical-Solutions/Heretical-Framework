using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The result of a drain decision: how many elements to grow before retrying
	/// the take, or that the pop should fail.
	/// </summary>
	public enum EDrainOutcome
	{
		/// <summary>Grow by the resolved amount and retry the take.</summary>
		GROW_AND_RETRY,

		/// <summary>Fail the pop (throw or return false, per the call site).</summary>
		FAIL
	}

	/// <summary>
	/// A drain strategy: decides what a sync pool core does when no pushed element
	/// is available. Selected once at construction from
	/// <see cref="PoolPolicy.DrainResponse"/>; no per-call feature branching on the
	/// hot path.
	/// </summary>
	public interface IDrainStrategy
	{
		/// <summary>
		/// Resolves the drain decision.
		/// </summary>
		/// <param name="policy">The pool policy.</param>
		/// <param name="currentCapacity">Current capacity.</param>
		/// <param name="growAmount">
		/// When the outcome is <see cref="EDrainOutcome.GROW_AND_RETRY"/>, the number
		/// of elements to grow.
		/// </param>
		/// <param name="logger">Logger for diagnostics.</param>
		EDrainOutcome Resolve(
			in PoolPolicy policy,
			int currentCapacity,
			out int growAmount,
			ILogger logger);
	}
}
