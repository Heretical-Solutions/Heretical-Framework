namespace HereticalSolutions.ObjectPools.Decorators.Variants
{
	/// <summary>
	/// A pop argument forcing selection of a specific variant (bypassing the
	/// weighted-random roll).
	/// </summary>
	public sealed class VariantArgument
		: IPoolPopArgument
	{
		/// <summary>The variant index to pop from.</summary>
		public int Variant;
	}
}
