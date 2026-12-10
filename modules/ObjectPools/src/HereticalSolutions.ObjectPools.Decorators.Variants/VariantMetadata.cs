namespace HereticalSolutions.ObjectPools.Decorators.Variants
{
	/// <summary>
	/// <see cref="IContainsVariant"/> implementation.
	/// </summary>
	public sealed class VariantMetadata
		: IContainsVariant
	{
		/// <inheritdoc/>
		public int Variant { get; set; } = -1;
	}
}
