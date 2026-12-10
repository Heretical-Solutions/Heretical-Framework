using System;
using System.Collections;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="CollectionVisitor"/> — handwritten.
	/// </summary>
	public partial class CollectionVisitor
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

			if (!command.FormatSerializer.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK SERIALIZATION OF COLLECTION {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			if (!(visitableObject is IList list))
			{
				return false;
			}

			var elementType = GetElementType(visitableType);

			if (!await serializer.SerializeBlockAsync<string>(
				typeResolver.Resolve(elementType),
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!await serializer.SerializeBlockAsync<int>(
				list.Count,
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (var element in list)
			{
				if (!await ObjectDiscriminatorAsyncBlock.WriteDiscriminatedBlockAsync(
					serializer,
					elementType,
					element,
					typeResolver,
					logger,
					asyncContext,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}
			}

			return true;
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

			if (!command.FormatSerializer.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK DESERIALIZATION OF COLLECTION {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return (false, default);
			}

			var (elementTypeOk, elementTypeName) = await serializer.DeserializeBlockAsync<string>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!elementTypeOk)
			{
				return (false, default);
			}

			var elementType = typeResolver.Resolve(elementTypeName);

			if (elementType == null)
			{
				return (false, default);
			}

			var (countOk, count) = await serializer.DeserializeBlockAsync<int>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!countOk)
			{
				return (false, default);
			}

			var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(elementType);

			var list = (IList)Activator.CreateInstance(listType);

			for (int i = 0; i < count; i++)
			{
				var (elementOk, element) = await ObjectDiscriminatorAsyncBlock.ReadDiscriminatedBlockAsync(
					serializer,
					elementType,
					typeResolver,
					logger,
					asyncContext,
					blockOffset, blockSize, bufferRules);

				if (!elementOk)
				{
					return (false, default);
				}

				list.Add(element);
			}

			return (true, list);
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
			var (success, freshObject) = await VisitLoadBlockAsync(
				serializer,
				visitableType,
				asyncContext,
				blockOffset, blockSize, bufferRules);

			if (!success)
			{
				return false;
			}

			if (!(visitableObject is IList targetList)
				|| !(freshObject is IList freshList))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A LIST: {visitableType.Name}");

				return false;
			}

			targetList.Clear();

			foreach (var element in freshList)
			{
				targetList.Add(element);
			}

			return true;
		}

		#endregion

		#endregion
	}
}
