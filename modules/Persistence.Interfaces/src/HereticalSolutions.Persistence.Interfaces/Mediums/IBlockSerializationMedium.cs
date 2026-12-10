using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block medium: operates within a window of the medium's
	/// buffer/stream. Mediums that cannot window (string mediums, prefs) reject
	/// block operations with a documented logged failure.
	/// </summary>
	public interface IBlockSerializationMedium
	{
		#region Read

		/// <summary>Reads a value from the block window.</summary>
		bool ReadBlock<TValue>(
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Reads a value of the given type from the block window.</summary>
		bool ReadBlock(
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Write

		/// <summary>Writes a value into the block window.</summary>
		bool WriteBlock<TValue>(
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Writes a value of the given type into the block window.</summary>
		bool WriteBlock(
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Append

		/// <summary>Appends a value within the block window.</summary>
		bool AppendBlock<TValue>(
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Appends a value of the given type within the block window.</summary>
		bool AppendBlock(
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
