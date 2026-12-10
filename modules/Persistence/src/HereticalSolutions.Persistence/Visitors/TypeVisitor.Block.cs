using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="TypeVisitor"/> — handwritten.
	/// </summary>
	public partial class TypeVisitor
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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			if (!(concreteVisitor is IBlockSerializationVisitor blockVisitor))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockVisitor.VisitSaveBlock(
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

			if (!TryGetVisitor(
				visitableType,
				null,
				out var concreteVisitor))
			{
				return false;
			}

			if (!(concreteVisitor is IBlockSerializationVisitor blockVisitor))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockVisitor.VisitLoadBlock(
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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			if (!(concreteVisitor is IBlockSerializationVisitor blockVisitor))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"VISITOR {concreteVisitor.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockVisitor.VisitPopulateBlock(
				serializer,
				visitableType,
				visitableObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion
	}
}
