using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async variant of <see cref="EmbeddingVisitor"/> — handwritten. Scoped child
	/// command with swapped format + cached string medium; async re-entry.
	/// </summary>
	public partial class EmbeddingVisitor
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

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return false;
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return false;
			}

			string embeddedPayload = null;

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				if (!await serializer.SerializeAsync(
					visitableType,
					visitableObject,
					asyncContext))
				{
					return false;
				}

				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				embeddedPayload = cachedMedium?.Value;
			}

			if (embeddedPayload == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"EMBEDDING PRODUCED NO PAYLOAD FOR TYPE: {visitableType.Name}");

				return false;
			}

			return await serializer.SerializeAsync<string>(embeddedPayload, asyncContext);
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

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return (false, default);
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return (false, default);
			}

			var (readOk, embeddedPayload) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!readOk)
			{
				return (false, default);
			}

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				if (cachedMedium == null)
				{
					return (false, default);
				}

				cachedMedium.Value = embeddedPayload;

				return await serializer.DeserializeAsync(
					visitableType,
					asyncContext);
			}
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

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return false;
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return false;
			}

			var (readOk, embeddedPayload) = await serializer.DeserializeAsync<string>(asyncContext);

			if (!readOk)
			{
				return false;
			}

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				if (cachedMedium == null)
				{
					return false;
				}

				cachedMedium.Value = embeddedPayload;

				return await serializer.PopulateAsync(
					visitableType,
					visitableObject,
					asyncContext);
			}
		}

		#endregion

		#endregion
	}
}
