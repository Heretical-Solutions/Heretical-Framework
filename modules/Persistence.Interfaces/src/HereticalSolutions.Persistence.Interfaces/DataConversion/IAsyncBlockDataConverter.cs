using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous block data converter.
	/// </summary>
	public interface IAsyncBlockDataConverter
	{
		#region Read

		/// <summary>Asynchronously reads a value from the block window and converts it.</summary>
		Task<(bool, TValue)> ReadAndConvertBlockAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously reads a value of the given type from the block window and converts it.</summary>
		Task<(bool, object)> ReadAndConvertBlockAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Write

		/// <summary>Asynchronously converts the value and writes it into the block window.</summary>
		Task<bool> ConvertAndWriteBlockAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously converts the value of the given type and writes it into the block window.</summary>
		Task<bool> ConvertAndWriteBlockAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Append

		/// <summary>Asynchronously converts the value and appends it within the block window.</summary>
		Task<bool> ConvertAndAppendBlockAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously converts the value of the given type and appends it within the block window.</summary>
		Task<bool> ConvertAndAppendBlockAsync(
			DataConversionContext context,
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
