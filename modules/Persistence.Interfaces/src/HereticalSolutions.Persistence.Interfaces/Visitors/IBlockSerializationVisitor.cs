using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Synchronous block visitor: per-type custom logic within a medium window.
	/// Mirrors <see cref="ISerializationVisitor"/> with block parameters.
	/// </summary>
	public interface IBlockSerializationVisitor
	{
		#region CanVisit

		/// <inheritdoc cref="ISerializationVisitor.CanVisit{TVisitable}(TVisitable)"/>
		bool CanVisit<TVisitable>(
			TVisitable visitable);

		/// <inheritdoc cref="ISerializationVisitor.CanVisit(Type, object)"/>
		bool CanVisit(
			Type visitableType,
			object visitableObject);

		#endregion

		#region VisitSaveBlock

		/// <summary>Serializes the value into the block window.</summary>
		bool VisitSaveBlock<TVisitable>(
			IBlockSerializer serializer,
			TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Serializes the value as the given type into the block window.</summary>
		bool VisitSaveBlock(
			IBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region VisitLoadBlock

		/// <summary>Deserializes a value from the block window.</summary>
		bool VisitLoadBlock<TVisitable>(
			IBlockSerializer serializer,
			out TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Deserializes a value of the given type from the block window.</summary>
		bool VisitLoadBlock(
			IBlockSerializer serializer,
			Type visitableType,
			out object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region VisitPopulateBlock

		/// <summary>Populates the target in place from the block window.</summary>
		bool VisitPopulateBlock<TVisitable>(
			IBlockSerializer serializer,
			TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Populates the target of the given type in place from the block window.</summary>
		bool VisitPopulateBlock(
			IBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
