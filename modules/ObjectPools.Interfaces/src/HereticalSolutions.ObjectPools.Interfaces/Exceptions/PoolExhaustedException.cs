namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Thrown when a pool cannot satisfy a <c>Pop</c> because no element is
	/// available and the drain policy does not grow (or growth is capped).
	/// </summary>
	public class PoolExhaustedException
		: PoolException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public PoolExhaustedException(
			string message)
			: base(message)
		{
		}
	}
}
