namespace HereticalSolutions.Metadata
{
	/// <summary>
	/// A single mutable metadata slot. Formalizes the "IContainsX" pattern:
	/// the slot itself is stored in a metadata container under some binding
	/// type, and consumers mutate <see cref="Value"/> through this contract
	/// instead of casting to a concrete metadata class.
	/// </summary>
	public interface IMetadataSlot<T>
	{
		T Value { get; set; }

		bool HasValue { get; }

		void Clear();
	}
}
