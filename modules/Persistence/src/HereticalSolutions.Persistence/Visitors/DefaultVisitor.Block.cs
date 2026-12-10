using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Block variant of <see cref="DefaultVisitor"/> — handwritten. Delegates to
	/// the format's block interface.
	/// </summary>
	public partial class DefaultVisitor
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

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IBlockFormatSerializer blockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockFormat.SerializeBlock(
				formatContext,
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

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IBlockFormatSerializer blockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockFormat.DeserializeBlock(
				formatContext,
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
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IBlockFormatSerializer blockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			if (!blockFormat.DeserializeBlock(
				formatContext,
				visitableType,
				out var freshInstance,
				blockOffset,
				blockSize,
				bufferRules))
			{
				return false;
			}

			MemberAccessPlanCache
				.GetPlan(visitableType)
				.CopySerializableMembers(
					freshInstance,
					visitableObject);

			return true;
		}

		#endregion

		#endregion
	}
}
