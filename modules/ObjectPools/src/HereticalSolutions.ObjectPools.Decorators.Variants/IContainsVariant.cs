namespace HereticalSolutions.ObjectPools.Decorators.Variants
{
	/// <summary>
	/// Metadata marking a lease as belonging to a weighted-random variant child pool.
	/// </summary>
	public interface IContainsVariant
	{
		/// <summary>The variant index this lease belongs to (-1 = none).</summary>
		int Variant { get; }
	}
}
