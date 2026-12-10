using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block data converter: operates within a window of the
	/// medium's buffer/stream.
	/// </summary>
	public interface IBlockDataConverter
	{
		#region Read

		/// <summary>Reads a value from the block window and converts it.</summary>
		bool ReadAndConvertBlock<TValue>(
			DataConversionContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Reads a value of the given type from the block window and converts it.</summary>
		bool ReadAndConvertBlock(
			DataConversionContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Write

		/// <summary>Converts the value and writes it into the block window.</summary>
		bool ConvertAndWriteBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Converts the value of the given type and writes it into the block window.</summary>
		bool ConvertAndWriteBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Append

		/// <summary>Converts the value and appends it within the block window.</summary>
		bool ConvertAndAppendBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Converts the value of the given type and appends it within the block window.</summary>
		bool ConvertAndAppendBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
