using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="DictionaryVisitor"/> — handwritten.
	/// Combines the async and block decompositions.
	/// </summary>
	public partial class DictionaryVisitor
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

			var format = command.FormatSerializer;

			if (!format.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK SERIALIZATION OF DICTIONARY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			return await SaveSequentialBlockAsync(
				serializer,
				visitableType,
				visitableObject,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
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

			var format = command.FormatSerializer;

			if (!format.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK DESERIALIZATION OF DICTIONARY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return (false, default);
			}

			return await LoadSequentialBlockAsync(
				serializer,
				visitableType,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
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
				blockOffset,
				blockSize,
				bufferRules);

			if (!success)
			{
				return false;
			}

			if (!(visitableObject is System.Collections.IDictionary targetDictionary)
				|| !(freshObject is System.Collections.IDictionary freshDictionary))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A DICTIONARY: {visitableType.Name}");

				return false;
			}

			targetDictionary.Clear();

			foreach (System.Collections.DictionaryEntry entry in freshDictionary)
			{
				targetDictionary[entry.Key] = entry.Value;
			}

			return true;
		}

		#endregion

		#endregion

		#region Sequential block IO (async)

		private async Task<bool> SaveSequentialBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			if (!await serializer.SerializeBlockAsync<string>(
				typeResolver.Resolve(keyType),
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!await serializer.SerializeBlockAsync<string>(
				typeResolver.Resolve(valueType),
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!await serializer.SerializeBlockAsync<int>(
				dictionary.Count,
				asyncContext, blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				if (!await ObjectDiscriminatorAsyncBlock.WriteDiscriminatedBlockAsync(
					serializer,
					keyType,
					entry.Key,
					typeResolver,
					logger,
					asyncContext,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}

				if (!await ObjectDiscriminatorAsyncBlock.WriteDiscriminatedBlockAsync(
					serializer,
					valueType,
					entry.Value,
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

		private async Task<(bool, object)> LoadSequentialBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			var (keyTypeOk, keyTypeName) = await serializer.DeserializeBlockAsync<string>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!keyTypeOk)
			{
				return (false, default);
			}

			var (valueTypeOk, valueTypeName) = await serializer.DeserializeBlockAsync<string>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!valueTypeOk)
			{
				return (false, default);
			}

			var keyType = typeResolver.Resolve(keyTypeName);

			var valueType = typeResolver.Resolve(valueTypeName);

			if (keyType == null || valueType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE DICTIONARY KEY/VALUE TYPES: {keyTypeName} / {valueTypeName}");

				return (false, default);
			}

			var (countOk, count) = await serializer.DeserializeBlockAsync<int>(
				asyncContext, blockOffset, blockSize, bufferRules);

			if (!countOk)
			{
				return (false, default);
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			for (int i = 0; i < count; i++)
			{
				var (keyOk, key) = await ObjectDiscriminatorAsyncBlock.ReadDiscriminatedBlockAsync(
					serializer,
					keyType,
					typeResolver,
					logger,
					asyncContext,
					blockOffset, blockSize, bufferRules);

				if (!keyOk)
				{
					return (false, default);
				}

				var (valueOk, value) = await ObjectDiscriminatorAsyncBlock.ReadDiscriminatedBlockAsync(
					serializer,
					valueType,
					typeResolver,
					logger,
					asyncContext,
					blockOffset, blockSize, bufferRules);

				if (!valueOk)
				{
					return (false, default);
				}

				dictionary[key] = value;
			}

			return (true, dictionary);
		}

		#endregion
	}
}
