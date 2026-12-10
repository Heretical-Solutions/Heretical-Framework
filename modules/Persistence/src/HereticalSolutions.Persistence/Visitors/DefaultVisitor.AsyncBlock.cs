using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Async-block variant of <see cref="DefaultVisitor"/> — handwritten.
	/// </summary>
	public partial class DefaultVisitor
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

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IAsyncBlockFormatSerializer asyncBlockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return false;
			}

			return await asyncBlockFormat.SerializeBlockAsync(
				formatContext,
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

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IAsyncBlockFormatSerializer asyncBlockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return (false, default);
			}

			return await asyncBlockFormat.DeserializeBlockAsync(
				formatContext,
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
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			if (!(command.FormatSerializer is IAsyncBlockFormatSerializer asyncBlockFormat))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"FORMAT {command.FormatSerializer.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return false;
			}

			var (success, freshInstance) = await asyncBlockFormat.DeserializeBlockAsync(
				formatContext,
				visitableType,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			if (!success)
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
