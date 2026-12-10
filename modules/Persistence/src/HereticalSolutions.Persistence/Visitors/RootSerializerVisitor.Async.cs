using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="RootSerializerVisitor"/>. Handwritten; same
	/// dispatch chain with async re-entry. Child visitors that lack async support
	/// fall back to sync when the command allows it.
	/// </summary>
	public partial class RootSerializerVisitor
		: IAsyncSerializationVisitor
	{
		#region IAsyncSerializationVisitor

		#region VisitSave

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitSaveAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitSaveAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IAsyncSerializationVisitable asyncVisitable)
			{
				return await asyncVisitable.AcceptSaveAsync(
					this,
					serializer,
					asyncContext);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IAsyncSerializationVisitor asyncTypeVisitor
				&& asyncTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncTypeVisitor.VisitSaveAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncSerializationVisitor asyncEmbeddingVisitor
				&& asyncEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncEmbeddingVisitor.VisitSaveAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// 4. Default visitor
			if (defaultVisitor is IAsyncSerializationVisitor asyncDefaultVisitor)
			{
				return await asyncDefaultVisitor.VisitSaveAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return VisitSave(
					(ISerializer)serializer,
					visitableType,
					visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC VISITOR IN THE CHAIN SUPPORTS {visitableType.Name} AND NO FALLBACK-TO-SYNC");

			return false;
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public async Task<(bool, TVisitable)> VisitLoadAsync<TVisitable>(
			IAsyncSerializer serializer,
			AsyncExecutionContext asyncContext)
		{
			var (success, visitableObject) = await VisitLoadAsync(
				serializer,
				typeof(TVisitable),
				asyncContext);

			return (success, success ? (TVisitable)visitableObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> VisitLoadAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext)
		{
			// 1. Type-registered visitors
			if (typeVisitor is IAsyncSerializationVisitor asyncTypeVisitor
				&& asyncTypeVisitor.CanVisit(visitableType, null))
			{
				return await asyncTypeVisitor.VisitLoadAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			// 2. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncSerializationVisitor asyncEmbeddingVisitor
				&& asyncEmbeddingVisitor.CanVisit(visitableType, null))
			{
				return await asyncEmbeddingVisitor.VisitLoadAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			// 3. Default visitor
			if (defaultVisitor is IAsyncSerializationVisitor asyncDefaultVisitor)
			{
				return await asyncDefaultVisitor.VisitLoadAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				var success = VisitLoad(
					(ISerializer)serializer,
					visitableType,
					out var visitableObject);

				return (success, visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC VISITOR IN THE CHAIN SUPPORTS {visitableType.Name} AND NO FALLBACK-TO-SYNC");

			return (false, default);
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateAsync<TVisitable>(
			IAsyncSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext)
		{
			return await VisitPopulateAsync(
				serializer,
				typeof(TVisitable),
				visitable,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> VisitPopulateAsync(
			IAsyncSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext)
		{
			// 1. Visitable self-dispatch
			if (visitableObject is IAsyncSerializationVisitable asyncVisitable)
			{
				return await asyncVisitable.AcceptPopulateAsync(
					this,
					serializer,
					asyncContext);
			}

			// 2. Type-registered visitors
			if (typeVisitor is IAsyncSerializationVisitor asyncTypeVisitor
				&& asyncTypeVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncTypeVisitor.VisitPopulateAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor is IAsyncSerializationVisitor asyncEmbeddingVisitor
				&& asyncEmbeddingVisitor.CanVisit(visitableType, visitableObject))
			{
				return await asyncEmbeddingVisitor.VisitPopulateAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// 4. Default visitor
			if (defaultVisitor is IAsyncSerializationVisitor asyncDefaultVisitor)
			{
				return await asyncDefaultVisitor.VisitPopulateAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return VisitPopulate(
					(ISerializer)serializer,
					visitableType,
					visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"NO ASYNC VISITOR IN THE CHAIN SUPPORTS {visitableType.Name} AND NO FALLBACK-TO-SYNC");

			return false;
		}

		#endregion

		#endregion
	}
}
