namespace HereticalSolutions.ObjectPools.Decorators.Address
{
	/// <summary>
	/// Metadata marking a lease as belonging to an addressed child pool.
	/// </summary>
	/// <typeparam name="TUUID">The UUID type.</typeparam>
	public interface IContainsAddress<TUUID>
		where TUUID : struct
	{
		/// <summary>The full address string this lease was popped from.</summary>
		string FullAddress { get; }

		/// <summary>The resolved UUID (cached after first resolution).</summary>
		TUUID UUID { get; }
	}
}
