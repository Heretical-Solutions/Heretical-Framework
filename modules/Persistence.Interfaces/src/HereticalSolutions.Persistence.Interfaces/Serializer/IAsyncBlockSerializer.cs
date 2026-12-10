using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous block serializer: combines <see cref="IAsyncSerializer"/>
	/// and <see cref="IBlockSerializer"/> semantics.
	/// </summary>
	public interface IAsyncBlockSerializer
		: ISerializerWithMediumControls,
		  ISerializerWithCommandStack,
		  IHasIODestination,
		  IHasReadWriteControl
	{
		#region Serialize

		/// <summary>
		/// Asynchronously serializes the value into the block window.
		/// </summary>
		Task<bool> SerializeBlockAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Asynchronously serializes the value as the given type into the block window.
		/// </summary>
		Task<bool> SerializeBlockAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Deserialize

		/// <summary>
		/// Asynchronously deserializes a value from the block window.
		/// </summary>
		Task<(bool, TValue)> DeserializeBlockAsync<TValue>(
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Asynchronously deserializes a value of the given type from the block window.
		/// </summary>
		Task<(bool, object)> DeserializeBlockAsync(
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Populate

		/// <summary>
		/// Asynchronously populates an existing target from the block window.
		/// </summary>
		Task<bool> PopulateBlockAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Asynchronously populates an existing target of the given type from the block window.
		/// </summary>
		Task<bool> PopulateBlockAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
