namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Thrown when an operation would exceed a pool's maximum capacity.
	/// </summary>
	public class PoolCapacityException
		: PoolException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public PoolCapacityException(
			string message)
			: base(message)
		{
		}
	}
}
