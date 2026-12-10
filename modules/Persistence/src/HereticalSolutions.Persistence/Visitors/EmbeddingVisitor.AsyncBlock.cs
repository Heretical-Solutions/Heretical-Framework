using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="EmbeddingVisitor"/> — handwritten.
	/// </summary>
	public partial class EmbeddingVisitor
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
				if (!await serializer.SerializeBlockAsync(
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset, blockSize, bufferRules))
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
				return false;
			}

			return await serializer.SerializeBlockAsync<string>(
				embeddedPayload,
				asyncContext,
				blockOffset, blockSize, bufferRules);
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
				return (false, default);
			}

			var (readOk, embeddedPayload) = await serializer.DeserializeBlockAsync<string>(
				asyncContext,
				blockOffset, blockSize, bufferRules);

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

				return await serializer.DeserializeBlockAsync(
					visitableType,
					asyncContext,
					blockOffset, blockSize, bufferRules);
			}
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
				return false;
			}

			var (readOk, embeddedPayload) = await serializer.DeserializeBlockAsync<string>(
				asyncContext,
				blockOffset, blockSize, bufferRules);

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

				return await serializer.PopulateBlockAsync(
					visitableType,
					visitableObject,
					asyncContext,
					blockOffset, blockSize, bufferRules);
			}
		}

		#endregion

		#endregion
	}
}
