namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Thrown at build time when a <see cref="PoolPolicy"/> contains an illegal
	/// combination of settings (e.g. <c>WAIT</c> drain on a sync pool,
	/// <c>RECYCLE_*</c> on a non-lease pool, min capacity above initial).
	/// </summary>
	public class PoolPolicyException
		: PoolException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public PoolPolicyException(
			string message)
			: base(message)
		{
		}
	}
}
