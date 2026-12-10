using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="DictionaryVisitor"/> — handwritten. Sequential
	/// writes within a block window honour blockOffset/blockSize (SeqBinary +
	/// stream mediums are the legal pairing; the builder rejects block +
	/// whole-object formats).
	/// </summary>
	public partial class DictionaryVisitor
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

			var format = command.FormatSerializer;

			// Block operations are only legal on sequential formats (member-by-member
			// within the window). Whole-object formats can't bound their output.
			if (!format.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK SERIALIZATION OF DICTIONARY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT — " +
						$"{format.GetType().Name} is whole-object");

				return false;
			}

			return SaveSequentialBlock(
				serializer,
				visitableType,
				visitableObject,
				blockOffset,
				blockSize,
				bufferRules);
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

			var format = command.FormatSerializer;

			if (!format.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK DESERIALIZATION OF DICTIONARY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			return LoadSequentialBlock(
				serializer,
				visitableType,
				out visitableObject,
				blockOffset,
				blockSize,
				bufferRules);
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
			// D3: load fresh from the block window, then Clear + re-add
			if (!VisitLoadBlock(
				serializer,
				visitableType,
				out var freshObject,
				blockOffset,
				blockSize,
				bufferRules))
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

		#region Sequential block IO

		private bool SaveSequentialBlock(
			IBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			if (!(visitableObject is System.Collections.IDictionary dictionary))
			{
				return false;
			}

			GetKeyValueTypes(visitableType, out var keyType, out var valueType);

			if (!serializer.SerializeBlock<string>(
				typeResolver.Resolve(keyType),
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!serializer.SerializeBlock<string>(
				typeResolver.Resolve(valueType),
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!serializer.SerializeBlock<int>(
				dictionary.Count,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (System.Collections.DictionaryEntry entry in dictionary)
			{
				if (!ObjectDiscriminatorBlock.WriteDiscriminatedBlock(
					serializer,
					keyType,
					entry.Key,
					typeResolver,
					logger,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}

				if (!ObjectDiscriminatorBlock.WriteDiscriminatedBlock(
					serializer,
					valueType,
					entry.Value,
					typeResolver,
					logger,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}
			}

			return true;
		}

		private bool LoadSequentialBlock(
			IBlockSerializer serializer,
			Type visitableType,
			out object visitableObject,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			visitableObject = default;

			if (!serializer.DeserializeBlock<string>(
				out var keyTypeName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!serializer.DeserializeBlock<string>(
				out var valueTypeName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var keyType = typeResolver.Resolve(keyTypeName);

			var valueType = typeResolver.Resolve(valueTypeName);

			if (keyType == null || valueType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE DICTIONARY KEY/VALUE TYPES: {keyTypeName} / {valueTypeName}");

				return false;
			}

			if (!serializer.DeserializeBlock<int>(
				out var count,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var dictionaryType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

			var dictionary = (System.Collections.IDictionary)Activator.CreateInstance(dictionaryType);

			for (int i = 0; i < count; i++)
			{
				if (!ObjectDiscriminatorBlock.ReadDiscriminatedBlock(
					serializer,
					keyType,
					out var key,
					typeResolver,
					logger,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}

				if (!ObjectDiscriminatorBlock.ReadDiscriminatedBlock(
					serializer,
					valueType,
					out var value,
					typeResolver,
					logger,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}

				dictionary[key] = value;
			}

			visitableObject = dictionary;

			return true;
		}

		#endregion
	}
}
