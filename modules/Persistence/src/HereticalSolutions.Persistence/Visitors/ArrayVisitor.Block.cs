using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="ArrayVisitor"/> — handwritten.
	/// </summary>
	public partial class ArrayVisitor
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
						$"BLOCK SERIALIZATION OF ARRAY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

				return false;
			}

			if (!(visitableObject is Array array))
			{
				return false;
			}

			var elementType = visitableType.GetElementType() ?? typeof(object);

			if (!serializer.SerializeBlock<string>(
				typeResolver.Resolve(elementType),
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			if (!serializer.SerializeBlock<int>(
				array.Length,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			foreach (var element in array)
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
						$"BLOCK DESERIALIZATION OF ARRAY {visitableType.Name} REQUIRES A SEQUENTIAL FORMAT");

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
				out var length,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var array = Array.CreateInstance(elementType, length);

			for (int i = 0; i < length; i++)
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

				array.SetValue(element, i);
			}

			visitableObject = array;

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
			// Arrays cannot be resized in place (Stage 4.2 ruling)
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					$"POPULATE ON ROOT ARRAY {visitableType.Name} IS NOT SUPPORTED");

			return false;
		}

		#endregion

		#endregion
	}
}
