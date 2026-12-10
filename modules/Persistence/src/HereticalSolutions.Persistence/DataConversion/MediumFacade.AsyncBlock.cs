using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async-block variant of <see cref="MediumFacade"/> — pass-through to the
	/// medium's async-block interface when available, sync block pass-through
	/// otherwise.
	/// </summary>
	public partial class MediumFacade
		: IAsyncBlockDataConverter
	{
		#region IAsyncBlockDataConverter

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAndConvertBlockAsync<TValue>(
			DataConversionContext context,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.ReadBlockAsync<TValue>(
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			// Sync block pass-through (Caveat 10)
			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				var success = blockMedium.ReadBlock<TValue>(
					out var value,
					blockOffset,
					blockSize,
					bufferRules);

				return (success, value);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return (false, default(TValue));
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> ReadAndConvertBlockAsync(
			DataConversionContext context,
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.ReadBlockAsync(
					valueType,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				var success = blockMedium.ReadBlock(
					valueType,
					out var valueObject,
					blockOffset,
					blockSize,
					bufferRules);

				return (success, valueObject);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return (false, default(object));
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteBlockAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.WriteBlockAsync<TValue>(
					value,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				return blockMedium.WriteBlock<TValue>(
					value,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return false;
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndWriteBlockAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.WriteBlockAsync(
					valueType,
					valueObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				return blockMedium.WriteBlock(
					valueType,
					valueObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return false;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendBlockAsync<TValue>(
			DataConversionContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.AppendBlockAsync<TValue>(
					value,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				return blockMedium.AppendBlock<TValue>(
					value,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return false;
		}

		/// <inheritdoc/>
		public async Task<bool> ConvertAndAppendBlockAsync(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (context.Medium is IAsyncBlockSerializationMedium asyncBlockMedium)
			{
				return await asyncBlockMedium.AppendBlockAsync(
					valueType,
					valueObject,
					asyncContext,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (context.Medium is IBlockSerializationMedium blockMedium)
			{
				return blockMedium.AppendBlock(
					valueType,
					valueObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError(
					$"MEDIUM {context.Medium.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

			return false;
		}

		#endregion

		#endregion
	}
}
