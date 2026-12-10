namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Thrown when an element that is already in the pool is pushed again.
	/// </summary>
	public class DoublePushException
		: PoolException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public DoublePushException(
			string message)
			: base(message)
		{
		}
	}
}
