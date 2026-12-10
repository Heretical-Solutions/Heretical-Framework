using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Asynchronous block partial of <see cref="Serializer"/>.
	/// </summary>
	public partial class Serializer
		: IAsyncBlockSerializer
	{
		#region IAsyncBlockSerializer

		#region Serialize

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return SerializeBlock(value, blockOffset, blockSize, bufferRules);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncBlockVisitor.VisitSaveBlockAsync<TValue>(
							this, value, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: true,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return SerializeBlock(valueType, valueObject, blockOffset, blockSize, bufferRules);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncBlockVisitor.VisitSaveBlockAsync(
							this, valueType, valueObject, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: true,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeBlockAsync<TValue>(
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								var ok = DeserializeBlock<TValue>(
									out var syncValue, blockOffset, blockSize, bufferRules);

								return (ok, syncValue);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return (false, default(TValue));
						}

						return await asyncBlockVisitor.VisitLoadBlockAsync<TValue>(
							this, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: false,
					failureValue: (false, default(TValue)));
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeBlockAsync(
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								var ok = DeserializeBlock(
									valueType, out var syncValue, blockOffset, blockSize, bufferRules);

								return (ok, syncValue);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return (false, default(object));
						}

						return await asyncBlockVisitor.VisitLoadBlockAsync(
							this, valueType, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: false,
					failureValue: (false, default(object)));
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync<TValue>(
			TValue target,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return PopulateBlock(target, blockOffset, blockSize, bufferRules);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncBlockVisitor.VisitPopulateBlockAsync<TValue>(
							this, target, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: false,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync(
			Type valueType,
			object target,
			AsyncExecutionContext asyncContext,
			int blockOffset,
			int blockSize,
			EBufferRulesOfOperation bufferRules)
		{
			bool isRootCall = callDepth == 0;

			callDepth++;

			try
			{
				var command = CurrentCommand;

				return await ExecuteAsync(
					command,
					isRootCall,
					async cmd =>
					{
						if (!(cmd.Visitor is IAsyncBlockSerializationVisitor asyncBlockVisitor))
						{
							if (cmd.Arguments?.Has<IFallbackToSyncArgument>() ?? false)
							{
								return PopulateBlock(valueType, target, blockOffset, blockSize, bufferRules);
							}

							logger?.LogError(
								$"Visitor does not support async block operations: {cmd.Visitor.GetType().Name}");

							return false;
						}

						return await asyncBlockVisitor.VisitPopulateBlockAsync(
							this, valueType, target, asyncContext, blockOffset, blockSize, bufferRules);
					},
					isSerialization: false,
					failureValue: false);
			}
			finally
			{
				callDepth--;
			}
		}

		#endregion

		#endregion
	}
}
