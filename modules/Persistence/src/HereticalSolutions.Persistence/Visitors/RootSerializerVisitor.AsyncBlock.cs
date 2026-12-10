using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="RootSerializerVisitor"/> — handwritten.
	/// </summary>
	public partial class RootSerializerVisitor
		: IAsyncBlockSerializationVisitor
	{
		#region IAsyncBlockSerializationVisitor

		#region VisitSaveBlock

		/// <inheritdoc/>
		public async Task<bool> VisitSaveBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return await VisitSaveBlockAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitSaveBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IAsyncBlockSerializationVisitable asyncBlockVisitable)
			{
				return await asyncBlockVisitable.AcceptSaveBlockAsync(
					this,
					serializer,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IAsyncBlockSerializationVisitor asyncBlockTypeVisitor
				&& asyncBlockTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncBlockTypeVisitor.VisitSaveBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncBlockSerializationVisitor asyncBlockEmbeddingVisitor
				&& asyncBlockEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncBlockEmbeddingVisitor.VisitSaveBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 4. Default visitor
			if (defaultVisitor is IAsyncBlockSerializationVisitor asyncBlockDefaultVisitor)
			{
				return await asyncBlockDefaultVisitor.VisitSaveBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC-BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			return false;
		}

		#endregion

		#region VisitLoadBlock

		/// <inheritdoc/>
		public async Task<(bool, TVisitable)> VisitLoadBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var (success, visitableObject) = await VisitLoadBlockAsync(
				serializer,
				typeof(TVisitable),
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			return (success, success ? (TVisitable)visitableObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> VisitLoadBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Type-registered visitors
			if (typeVisitor is IAsyncBlockSerializationVisitor asyncBlockTypeVisitor
				&& asyncBlockTypeVisitor.CanVisit(visitableType, null))
			{
				return await asyncBlockTypeVisitor.VisitLoadBlockAsync(
					serializer,
					visitableType,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncBlockSerializationVisitor asyncBlockEmbeddingVisitor
				&& asyncBlockEmbeddingVisitor.CanVisit(visitableType, null))
			{
				return await asyncBlockEmbeddingVisitor.VisitLoadBlockAsync(
					serializer,
					visitableType,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Default visitor
			if (defaultVisitor is IAsyncBlockSerializationVisitor asyncBlockDefaultVisitor)
			{
				return await asyncBlockDefaultVisitor.VisitLoadBlockAsync(
					serializer,
					visitableType,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC-BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			return (false, default);
		}

		#endregion

		#region VisitPopulateBlock

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return await VisitPopulateBlockAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IAsyncBlockSerializationVisitable asyncBlockVisitable)
			{
				return await asyncBlockVisitable.AcceptPopulateBlockAsync(
					this,
					serializer,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IAsyncBlockSerializationVisitor asyncBlockTypeVisitor
				&& asyncBlockTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncBlockTypeVisitor.VisitPopulateBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncBlockSerializationVisitor asyncBlockEmbeddingVisitor
				&& asyncBlockEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncBlockEmbeddingVisitor.VisitPopulateBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// 4. Default visitor
			if (defaultVisitor is IAsyncBlockSerializationVisitor asyncBlockDefaultVisitor)
			{
				return await asyncBlockDefaultVisitor.VisitPopulateBlockAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC-BLOCK VISITOR IN THE CHAIN SUPPORTS {visitableType.Name}");

			return false;
		}

		#endregion

		#endregion
	}
}
