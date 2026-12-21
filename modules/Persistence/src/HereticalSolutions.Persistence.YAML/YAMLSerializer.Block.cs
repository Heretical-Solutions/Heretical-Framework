using System;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.YAML
{
	/// <summary>
	/// Block variant of <see cref="YAMLSerializer"/>. Whole-DTO serialized to a
	/// string, then written into the block window via the block converter.
	/// </summary>
	public partial class YAMLSerializer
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
			return SerializeBlock(
				context,
				typeof(TValue),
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
			var yaml = yamlSerializer.Serialize(
				valueObject,
				valueType);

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

			return blockConverter.ConvertAndWriteBlock<string>(
				dataConversionContext,
				yaml,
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
			var result = DeserializeBlock(
				context,
				typeof(TValue),
				out var valueObject,
				blockOffset,
				blockSize,
				bufferRules);

			value = result
				? (TValue)valueObject
				: default;

			return result;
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
			valueObject = default;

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

			if (!blockConverter.ReadAndConvertBlock<string>(
				dataConversionContext,
				out var yaml,
				blockOffset,
				blockSize,
				bufferRules))
			{
				return false;
			}

			try
			{
				valueObject = yamlDeserializer.Deserialize(
					yaml,
					valueType);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"YAML BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}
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
