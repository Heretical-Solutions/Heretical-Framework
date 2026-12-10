namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Thrown when an element is pushed to a pool it does not belong to.
	/// </summary>
	public class ForeignElementException
		: PoolException
	{
		/// <summary>Initializes the exception with a message.</summary>
		public ForeignElementException(
			string message)
			: base(message)
		{
		}
	}
}
