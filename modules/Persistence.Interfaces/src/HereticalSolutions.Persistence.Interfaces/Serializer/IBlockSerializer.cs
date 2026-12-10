using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block serializer: operates on a window (offset + size) of the
	/// medium's buffer/stream, honouring <see cref="EBufferRulesOfOperation"/>.
	/// Block semantics are defined per medium: stream mediums
	/// seek + partial IO; buffered mediums array windows; mediums that cannot
	/// window (e.g. string mediums, prefs) reject block operations with a
	/// documented logged failure.
	/// </summary>
	public interface IBlockSerializer
		: ISerializerWithMediumControls,
		  ISerializerWithCommandStack,
		  IHasIODestination,
		  IHasReadWriteControl
	{
		#region Serialize

		/// <summary>
		/// Serializes the value into the block window of the current command's medium.
		/// </summary>
		/// <param name="blockOffset">Byte offset into the medium's buffer/stream.</param>
		/// <param name="blockSize">Window size in bytes; -1 = to the end.</param>
		/// <param name="bufferRules">Post-operation buffer handling flags.</param>
		bool SerializeBlock<TValue>(
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Serializes the value as the given type into the block window.
		/// </summary>
		bool SerializeBlock(
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Deserialize

		/// <summary>
		/// Deserializes a value from the block window of the current command's medium.
		/// </summary>
		bool DeserializeBlock<TValue>(
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Deserializes a value of the given type from the block window.
		/// </summary>
		bool DeserializeBlock(
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region Populate

		/// <summary>
		/// Populates an existing target from the block window, mutating in place.
		/// </summary>
		bool PopulateBlock<TValue>(
			TValue target,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>
		/// Populates an existing target of the given type from the block window.
		/// </summary>
		bool PopulateBlock(
			Type valueType,
			object target,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
