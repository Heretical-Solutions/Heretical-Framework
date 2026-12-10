using HereticalSolutions.Logging;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Fail drain: never grow. The pop fails (throw or false per the call site).
	/// Covers both <see cref="EDrainResponse.TRY_POP"/> and
	/// <see cref="EDrainResponse.THROW"/> at the strategy level; the distinction is
	/// only which public method the caller invoked.
	/// </summary>
	public sealed class FailDrainStrategy
		: IDrainStrategy
	{
		/// <summary>A shared instance.</summary>
		public static readonly FailDrainStrategy Instance = new FailDrainStrategy();

		private FailDrainStrategy()
		{
		}

		/// <inheritdoc/>
		public EDrainOutcome Resolve(
			in PoolPolicy policy,
			int currentCapacity,
			out int growAmount,
			ILogger logger)
		{
			growAmount = 0;

			return EDrainOutcome.FAIL;
		}
	}
}
