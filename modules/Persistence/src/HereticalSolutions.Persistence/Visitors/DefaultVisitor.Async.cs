using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="DefaultVisitor"/> — handwritten. Delegates to
	/// the format's async interface; falls back to sync when allowed.
	/// </summary>
	public partial class DefaultVisitor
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
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (command.FormatSerializer is IAsyncFormatSerializer asyncFormat)
			{
				return await asyncFormat.SerializeAsync(
					formatContext,
					visitableType,
					visitableObject,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (command.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return command
					.FormatSerializer
					.Serialize(
						formatContext,
						visitableType,
						visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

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
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (command.FormatSerializer is IAsyncFormatSerializer asyncFormat)
			{
				return await asyncFormat.DeserializeAsync(
					formatContext,
					visitableType,
					asyncContext);
			}

			// Fallback to sync when allowed
			if (command.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				var success = command
					.FormatSerializer
					.Deserialize(
						formatContext,
						visitableType,
						out var visitableObject);

				return (success, visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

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
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (command.FormatSerializer is IAsyncFormatSerializer asyncFormat)
			{
				var (success, freshInstance) = await asyncFormat.DeserializeAsync(
					formatContext,
					visitableType,
					asyncContext);

				if (!success)
				{
					return false;
				}

				MemberAccessPlanCache
					.GetPlan(visitableType)
					.CopySerializableMembers(
						freshInstance,
						visitableObject);

				return true;
			}

			// Fallback to sync when allowed
			if (command.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
			{
				return VisitPopulate(
					(HereticalSolutions.Persistence.ISerializer)serializer,
					visitableType,
					visitableObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC AND NO FALLBACK-TO-SYNC");

			return false;
		}

		#endregion

		#endregion
	}
}
