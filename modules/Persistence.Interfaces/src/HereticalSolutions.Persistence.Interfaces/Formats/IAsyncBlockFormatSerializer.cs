using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous block format serializer.
	/// </summary>
	public interface IAsyncBlockFormatSerializer
		: IFormat
	{
		#region Serialize

		/// <summary>Asynchronously serializes the value into the block window.</summary>
		Task<bool> SerializeBlockAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously serializes the value as the given type into the block window.</summary>
		Task<bool> SerializeBlockAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Deserialize

		/// <summary>Asynchronously deserializes a value from the block window.</summary>
		Task<(bool, TValue)> DeserializeBlockAsync<TValue>(
			FormatContext context,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously deserializes a value of the given type from the block window.</summary>
		Task<(bool, object)> DeserializeBlockAsync(
			FormatContext context,
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Populate

		/// <summary>Asynchronously populates the target from the block window.</summary>
		Task<bool> PopulateBlockAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously populates the target of the given type from the block window.</summary>
		Task<bool> PopulateBlockAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
