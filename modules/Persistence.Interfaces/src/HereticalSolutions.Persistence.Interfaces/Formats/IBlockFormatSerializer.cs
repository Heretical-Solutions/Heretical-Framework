using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block format serializer: operates within a window of the
	/// medium's buffer/stream.
	/// </summary>
	public interface IBlockFormatSerializer
		: IFormat
	{
		#region Serialize

		/// <summary>Serializes the value into the block window through the context.</summary>
		bool SerializeBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Serializes the value as the given type into the block window.</summary>
		bool SerializeBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Deserialize

		/// <summary>Deserializes a value from the block window.</summary>
		bool DeserializeBlock<TValue>(
			FormatContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Deserializes a value of the given type from the block window.</summary>
		bool DeserializeBlock(
			FormatContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Populate

		/// <summary>Populates the target from the block window.</summary>
		bool PopulateBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Populates the target of the given type from the block window.</summary>
		bool PopulateBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
