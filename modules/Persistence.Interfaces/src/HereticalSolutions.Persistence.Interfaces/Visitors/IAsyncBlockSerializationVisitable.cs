using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A type that knows how to serialize/populate itself asynchronously within
	/// a block window.
	/// </summary>
	public interface IAsyncBlockSerializationVisitable
	{
		/// <summary>Asynchronously serializes this instance into the block window.</summary>
		Task<bool> AcceptSaveBlockAsync(
			IAsyncBlockSerializationVisitor visitor,
			IAsyncBlockSerializer serializer,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules);

		/// <summary>Asynchronously populates this instance in place from the block window.</summary>
		Task<bool> AcceptPopulateBlockAsync(
			IAsyncBlockSerializationVisitor visitor,
			IAsyncBlockSerializer serializer,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules);
	}
}
