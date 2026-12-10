using System;

namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// A metadata container rented from a pool. Disposing the lease clears
	/// the container and returns it to the pool it was rented from.
	/// </summary>
	public interface IMetadataPoolLease
		: IMetadata,
		  IDisposable
	{
	}
}
