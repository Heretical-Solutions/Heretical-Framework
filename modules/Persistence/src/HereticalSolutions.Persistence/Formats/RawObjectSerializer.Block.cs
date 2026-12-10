using System;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Block variant of <see cref="RawObjectSerializer"/> — passthrough with block
	/// converter dispatch.
	/// </summary>
	public partial class RawObjectSerializer
		: IBlockFormatSerializer
	{
		#region IBlockFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool SerializeBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!(context.DataConverter is IBlockDataConverter blockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockConverter.ConvertAndWriteBlock<TValue>(
				dataConversionContext,
				value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool SerializeBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!(context.DataConverter is IBlockDataConverter blockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				return false;
			}

			return blockConverter.ConvertAndWriteBlock(
				dataConversionContext,
				valueType,
				valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public bool DeserializeBlock<TValue>(
			FormatContext context,
			out TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!(context.DataConverter is IBlockDataConverter blockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				value = default;

				return false;
			}

			return blockConverter.ReadAndConvertBlock<TValue>(
				dataConversionContext,
				out value,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool DeserializeBlock(
			FormatContext context,
			Type valueType,
			out object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!(context.DataConverter is IBlockDataConverter blockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT BLOCK OPERATIONS");

				valueObject = default;

				return false;
			}

			return blockConverter.ReadAndConvertBlock(
				dataConversionContext,
				valueType,
				out valueObject,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool PopulateBlock<TValue>(
			FormatContext context,
			TValue value,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return DeserializeBlock<TValue>(
				context,
				out _,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public bool PopulateBlock(
			FormatContext context,
			Type valueType,
			object valueObject,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return DeserializeBlock(
				context,
				valueType,
				out _,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#endregion
	}
}
