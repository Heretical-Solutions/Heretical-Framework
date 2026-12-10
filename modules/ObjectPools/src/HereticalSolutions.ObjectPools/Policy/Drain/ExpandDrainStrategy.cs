using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Expand drain: grow per the growth rule, then retry. Falls back to the
	/// policy's <see cref="PoolPolicy.OnMaxCapacity"/> response when the capacity
	/// ceiling is reached.
	/// </summary>
	public sealed class ExpandDrainStrategy
		: IDrainStrategy
	{
		/// <summary>A shared instance.</summary>
		public static readonly ExpandDrainStrategy Instance = new ExpandDrainStrategy();

		private ExpandDrainStrategy()
		{
		}

		/// <inheritdoc/>
		public EDrainOutcome Resolve(
			in PoolPolicy policy,
			int currentCapacity,
			out int growAmount,
			ILogger logger)
		{
			growAmount = GrowthResolver.Resolve(
				policy.Growth,
				currentCapacity,
				policy.MaxCapacity);

			if (growAmount > 0)
			{
				return EDrainOutcome.GROW_AND_RETRY;
			}

			// At capacity ceiling: only failure responses are reachable here for a
			// base pool (RECYCLE_* / WAIT are validated away for non-lease / sync).
			return EDrainOutcome.FAIL;
		}
	}
}
