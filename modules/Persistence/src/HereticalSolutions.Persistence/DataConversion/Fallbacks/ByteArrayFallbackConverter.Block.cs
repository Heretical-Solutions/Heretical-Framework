using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Block variant of <see cref="ByteArrayFallbackConverter"/>. The fallback itself
	/// is synchronous; the inner converter call is block when available.
	/// </summary>
	public partial class ByteArrayFallbackConverter
		: IBlockDataConverter
	{
		#region IBlockDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvertBlock<TValue>(
			DataConversionContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					value = default;

					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					logger?
						.Prepare(GetType(), ESeverity.ERROR)
						.LogError(
							$"INNER CONVERTER {innerDataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

					value = default;

					return false;
				}

				return blockInner.ReadAndConvertBlock<TValue>(
					context,
					out value,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"INNER CONVERTER {innerDataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				value = default;

				return false;
			}

			if (!blockInnerForFallback.ReadAndConvertBlock<byte[]>(
				context,
				out var fallbackValue,
				blockOffset,
				blockSize,
				bufferRules))
			{
				value = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType<TValue>(
				fallbackValue,
				out value);
		}

		/// <inheritdoc/>
		public bool ReadAndConvertBlock(
			DataConversionContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					valueObject = default;

					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					valueObject = default;

					return false;
				}

				return blockInner.ReadAndConvertBlock(
					context,
					valueType,
					out valueObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				valueObject = default;

				return false;
			}

			if (!blockInnerForFallback.ReadAndConvertBlock<byte[]>(
				context,
				out var fallbackValue,
				blockOffset,
				blockSize,
				bufferRules))
			{
				valueObject = default;

				return false;
			}

			return byteArrayConverter.ConvertFromTargetType(
				valueType,
				fallbackValue,
				out valueObject);
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWriteBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					return false;
				}

				return blockInner.ConvertAndWriteBlock<TValue>(
					context,
					value,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				return false;
			}

			return blockInnerForFallback.ConvertAndWriteBlock<byte[]>(
				context,
				fallbackValue,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool ConvertAndWriteBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					return false;
				}

				return blockInner.ConvertAndWriteBlock(
					context,
					valueType,
					valueObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				return false;
			}

			return blockInnerForFallback.ConvertAndWriteBlock<byte[]>(
				context,
				fallbackValue,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppendBlock<TValue>(
			DataConversionContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback<TValue>(context, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					return false;
				}

				return blockInner.ConvertAndAppendBlock<TValue>(
					context,
					value,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!byteArrayConverter.ConvertToTargetType<TValue>(
				value,
				out var fallbackValue))
			{
				return false;
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				return false;
			}

			return blockInnerForFallback.ConvertAndAppendBlock<byte[]>(
				context,
				fallbackValue,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppendBlock(
			DataConversionContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			if (!ShouldUseFallback(context, valueType, out bool success))
			{
				if (!success)
				{
					return false;
				}

				if (!(innerDataConverter is IBlockDataConverter blockInner))
				{
					return false;
				}

				return blockInner.ConvertAndAppendBlock(
					context,
					valueType,
					valueObject,
					blockOffset,
					blockSize,
					bufferRules);
			}

			if (!byteArrayConverter.ConvertToTargetType(
				valueType,
				valueObject,
				out var fallbackValue))
			{
				return false;
			}

			if (!(innerDataConverter is IBlockDataConverter blockInnerForFallback))
			{
				return false;
			}

			return blockInnerForFallback.ConvertAndAppendBlock<byte[]>(
				context,
				fallbackValue,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion
	}
}
