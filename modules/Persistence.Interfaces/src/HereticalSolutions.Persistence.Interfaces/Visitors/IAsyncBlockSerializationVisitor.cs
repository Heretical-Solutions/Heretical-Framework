using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous block visitor: combines
	/// <see cref="IAsyncSerializationVisitor"/> and
	/// <see cref="IBlockSerializationVisitor"/> semantics.
	/// </summary>
	public interface IAsyncBlockSerializationVisitor
	{
		#region CanVisit

		/// <inheritdoc cref="ISerializationVisitor.CanVisit{TVisitable}(TVisitable)"/>
		bool CanVisit<TVisitable>(
			TVisitable visitable);

		/// <inheritdoc cref="ISerializationVisitor.CanVisit(Type, object)"/>
		bool CanVisit(
			Type visitableType,
			object visitableObject);

		#endregion

		#region VisitSaveBlock

		/// <summary>Asynchronously serializes the value into the block window.</summary>
		Task<bool> VisitSaveBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously serializes the value as the given type into the block window.</summary>
		Task<bool> VisitSaveBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region VisitLoadBlock

		/// <summary>Asynchronously deserializes a value from the block window.</summary>
		Task<(bool, TVisitable)> VisitLoadBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously deserializes a value of the given type from the block window.</summary>
		Task<(bool, object)> VisitLoadBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion

		#region VisitPopulateBlock

		/// <summary>Asynchronously populates the target in place from the block window.</summary>
		Task<bool> VisitPopulateBlockAsync<TVisitable>(
			IAsyncBlockSerializer serializer,
			TVisitable visitable,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		/// <summary>Asynchronously populates the target of the given type in place from the block window.</summary>
		Task<bool> VisitPopulateBlockAsync(
			IAsyncBlockSerializer serializer,
			Type visitableType,
			object visitableObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);

		#endregion
	}
}
