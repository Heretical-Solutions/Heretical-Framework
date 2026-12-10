namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A type that knows how to serialize/populate itself within a block window.
	/// </summary>
	public interface IBlockSerializationVisitable
	{
		/// <summary>Serializes this instance into the block window.</summary>
		bool AcceptSaveBlock(
			IBlockSerializationVisitor visitor,
			IBlockSerializer serializer,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules);

		/// <summary>Populates this instance in place from the block window.</summary>
		bool AcceptPopulateBlock(
			IBlockSerializationVisitor visitor,
			IBlockSerializer serializer,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules);
	}
}
