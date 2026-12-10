using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="ArrayVisitor"/> — handwritten.
	/// </summary>
	public partial class ArrayVisitor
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
						$"BLOCK SERIALIZATION OF ARRAY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			if (!(visitableObject is Array array))
			{
				return false;
			}

			var elementType = visitableType.GetElementType() ?? typeof(object);

			if (!await serializer.SerializeBlockAsync<string>(
				typeResolver.Resolve(elementType),
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!await serializer.SerializeBlockAsync<int>(
				array.Length,
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (var element in array)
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
						$"BLOCK DESERIALIZATION OF ARRAY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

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

			var (lengthOk, length) = await serializer.DeserializeBlockAsync<int>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!lengthOk)
			{
				return (false, default);
			}

			var array = Array.CreateInstance(elementType, length);

			for (int i = 0; i < length; i++)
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

				array.SetValue(element, i);
			}

			return (true, array);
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
		public Task<bool> VisitPopulateBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			// Arrays cannot be resized in place (Stage 4.2 ruling)
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					$"POPULATE ON ROOT ARRAY {visitableType.Name} IS NOT SUPPORTED");

			return Task.FromResult(false);
		}

		#endregion

		#endregion
	}
}
