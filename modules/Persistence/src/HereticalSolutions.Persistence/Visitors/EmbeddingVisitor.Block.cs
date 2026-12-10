using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="EmbeddingVisitor"/> — handwritten.
	/// </summary>
	public partial class EmbeddingVisitor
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
				if (!serializer.SerializeBlock(
					visitableType,
					visitableObject,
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

			return serializer.SerializeBlock<string>(
				embeddedPayload,
				blockOffset, blockSize, bufferRules);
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
			visitableObject = default;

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

			if (!serializer.DeserializeBlock<string>(
				out var embeddedPayload,
				blockOffset, blockSize, bufferRules))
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

				return serializer.DeserializeBlock(
					visitableType,
					out visitableObject,
					blockOffset, blockSize, bufferRules);
			}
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

			if (!serializer.DeserializeBlock<string>(
				out var embeddedPayload,
				blockOffset, blockSize, bufferRules))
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

				return serializer.PopulateBlock(
					visitableType,
					visitableObject,
					blockOffset, blockSize, bufferRules);
			}
		}

		#endregion

		#endregion
	}
}
