namespace HereticalSolutions.ObjectPools.Decorators.Variants
{
	/// <summary>
	/// A weighted-random variant entry: an index and its selection weight.
	/// </summary>
	/// <typeparam name="T">The value type.</typeparam>
	public sealed class VariantContainer<T>
	{
		/// <summary>The variant index (child-pool key).</summary>
		public int Index;

		/// <summary>The selection weight (0..1; all variants should sum to 1).</summary>
		public float Chance;
	}
}
