using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="TypeVisitor"/> — handwritten. Resolves the
	/// concrete visitor, casts to the async interface, falls back to sync when
	/// the command allows.
	/// </summary>
	public partial class TypeVisitor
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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			if (concreteVisitor is IAsyncSerializationVisitor asyncVisitor)
			{
				return await asyncVisitor.VisitSaveAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return concreteVisitor.VisitSave(
					(HereticalSolutions.Persistence.ISerializer)serializer,
					visitableType,
					visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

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
			if (!TryGetVisitor(
				visitableType,
				null,
				out var concreteVisitor))
			{
				return (false, default);
			}

			if (concreteVisitor is IAsyncSerializationVisitor asyncVisitor)
			{
				return await asyncVisitor.VisitLoadAsync(
					serializer,
					visitableType,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				var success = concreteVisitor.VisitLoad(
					(HereticalSolutions.Persistence.ISerializer)serializer,
					visitableType,
					out var visitableObject);

				return (success, visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			if (concreteVisitor is IAsyncSerializationVisitor asyncVisitor)
			{
				return await asyncVisitor.VisitPopulateAsync(
					serializer,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (serializer.CurrentCommand.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return concreteVisitor.VisitPopulate(
					(HereticalSolutions.Persistence.ISerializer)serializer,
					visitableType,
					visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

			return false;
		}

		#endregion

		#endregion
	}
}
