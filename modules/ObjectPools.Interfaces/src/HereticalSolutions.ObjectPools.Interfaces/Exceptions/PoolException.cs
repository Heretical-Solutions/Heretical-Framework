using System;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Base class for all pool-related exceptions.
	/// </summary>
	public class PoolException
		: Exception
	{
		/// <summary>Initializes the exception with a message.</summary>
		public PoolException(
			string message)
			: base(message)
		{
		}

		/// <summary>Initializes the exception with a message and inner exception.</summary>
		public PoolException(
			string message,
			Exception innerException)
			: base(message, innerException)
		{
		}
	}
}
