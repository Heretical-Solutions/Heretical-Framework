using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="RootSerializerVisitor"/> — handwritten.
	/// </summary>
	public partial class RootSerializerVisitor
		: IBlockSerializationVisitor
	{
		#region IBlockSerializationVisitor

		#region VisitSaveBlock

		/// <inheritdoc/>
		public bool VisitSaveBlock<TVisitable>(
			IBlockSerializer serializer,
			TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return VisitSaveBlock(
				serializer,
				typeof(TVisitable),
				visitable,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool VisitSaveBlock(
			IBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IBlockSerializationVisitable blockVisitable)
			{
				return blockVisitable.AcceptSaveBlock(
					this,
					serializer,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IBlockSerializationVisitor blockTypeVisitor
				&& blockTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return blockTypeVisitor.VisitSaveBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IBlockSerializationVisitor blockEmbeddingVisitor
				&& blockEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return blockEmbeddingVisitor.VisitSaveBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 4. Default visitor
			if (defaultVisitor is IBlockSerializationVisitor blockDefaultVisitor)
			{
				return blockDefaultVisitor.VisitSaveBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			return false;
		}

		#endregion

		#region VisitLoadBlock

		/// <inheritdoc/>
		public bool VisitLoadBlock<TVisitable>(
			IBlockSerializer serializer,
			out TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var result = VisitLoadBlock(
				serializer,
				typeof(TVisitable),
				out var visitableObject,
				blockOffset,
				blockSize,
				bufferRules);

			visitable = result
				? (TVisitable)visitableObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool VisitLoadBlock(
			IBlockSerializer serializer,
			Type visitableType,
			out object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Type-registered visitors
			if (typeVisitor is IBlockSerializationVisitor blockTypeVisitor
				&& blockTypeVisitor.CanVisit(visitableType, null))
			{
				return blockTypeVisitor.VisitLoadBlock(
					serializer,
					visitableType,
					out visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Embedding visitor (nullable)
			if (embeddingVisitor is IBlockSerializationVisitor blockEmbeddingVisitor
				&& blockEmbeddingVisitor.CanVisit(visitableType, null))
			{
				return blockEmbeddingVisitor.VisitLoadBlock(
					serializer,
					visitableType,
					out visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Default visitor
			if (defaultVisitor is IBlockSerializationVisitor blockDefaultVisitor)
			{
				return blockDefaultVisitor.VisitLoadBlock(
					serializer,
					visitableType,
					out visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			visitableObject = default;

			return false;
		}

		#endregion

		#region VisitPopulateBlock

		/// <inheritdoc/>
		public bool VisitPopulateBlock<TVisitable>(
			IBlockSerializer serializer,
			TVisitable visitable,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return VisitPopulateBlock(
				serializer,
				typeof(TVisitable),
				visitable,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool VisitPopulateBlock(
			IBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IBlockSerializationVisitable blockVisitable)
			{
				return blockVisitable.AcceptPopulateBlock(
					this,
					serializer,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IBlockSerializationVisitor blockTypeVisitor
				&& blockTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return blockTypeVisitor.VisitPopulateBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IBlockSerializationVisitor blockEmbeddingVisitor
				&& blockEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return blockEmbeddingVisitor.VisitPopulateBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 4. Default visitor
			if (defaultVisitor is IBlockSerializationVisitor blockDefaultVisitor)
			{
				return blockDefaultVisitor.VisitPopulateBlock(
					serializer,
					visitableType,
					visitableObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			return false;
		}

		#endregion

		#endregion
	}
}
