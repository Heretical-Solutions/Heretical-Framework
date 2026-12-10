using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="TypeResolverVisitor"/> — handwritten.
	/// </summary>
	public partial class TypeResolverVisitor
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
			if (!(visitableObject is Type typeToSerialize))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"VISITABLE OBJECT IS NOT A TYPE: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var shortName = typeResolver.Resolve(typeToSerialize);

			if (string.IsNullOrEmpty(shortName))
			{
				return false;
			}

			return serializer.SerializeBlock<string>(
				shortName,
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

			if (!serializer.DeserializeBlock<string>(
				out var shortName,
				blockOffset, blockSize, bufferRules))
			{
				return false;
			}

			var resolvedType = typeResolver.Resolve(shortName);

			if (resolvedType == null)
			{
				return false;
			}

			visitableObject = resolvedType;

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
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					"POPULATE ON Type IS NOT SUPPORTED — Type is immutable");

			return false;
		}

		#endregion

		#endregion
	}
}
