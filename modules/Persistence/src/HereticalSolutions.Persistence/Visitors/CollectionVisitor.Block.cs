using System;
using System.Collections;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="CollectionVisitor"/> — handwritten.
	/// </summary>
	public partial class CollectionVisitor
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

			if (!serializer.SerializeBlock<string>(
				typeResolver.Resolve(elementType),
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!serializer.SerializeBlock<int>(
				list.Count,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (var element in list)
			{
				if (!ObjectDiscriminatorBlock.WriteDiscriminatedBlock(
					serializer,
					elementType,
					element,
					typeResolver,
					logger,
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

			if (!command.FormatSerializer.IsSequential)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"BLOCK DESERIALIZATION OF COLLECTION {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			if (!serializer.DeserializeBlock<string>(
				out var elementTypeName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var elementType = typeResolver.Resolve(elementTypeName);

			if (elementType == null)
			{
				return false;
			}

			if (!serializer.DeserializeBlock<int>(
				out var count,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(elementType);

			var list = (IList)Activator.CreateInstance(listType);

			for (int i = 0; i < count; i++)
			{
				if (!ObjectDiscriminatorBlock.ReadDiscriminatedBlock(
					serializer,
					elementType,
					out var element,
					typeResolver,
					logger,
					blockOffset, blockSize, bufferRules))
				{
					return false;
				}

				list.Add(element);
			}

			visitableObject = list;

			return true;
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
				blockOffset, blockSize, bufferRules))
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
