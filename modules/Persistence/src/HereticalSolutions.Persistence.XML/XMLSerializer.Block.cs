#if XML_SUPPORT

using System;
using System.IO;
using System.Xml.Serialization;

using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// Block variant of <see cref="XMLSerializer"/>. Whole-DTO (with surrogate
	/// mapping) serialized to a string, then written into the block window.
	/// </summary>
	public partial class XMLSerializer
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
			if (surrogateMap.TryGetValue(valueType, out var surrogateType))
			{
				if (!TryMapToSurrogate(valueObject, out var surrogate))
				{
					return false;
				}

				valueType = surrogateType;

				valueObject = surrogate;
			}

			string xml;

			try
			{
				var xmlSerializer = new XmlSerializer(valueType);

				using (var stringWriter = new StringWriter())
				{
					xmlSerializer.Serialize(stringWriter, valueObject);

					xml = stringWriter.ToString();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"XML SERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}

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
				xml,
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
				out var xml,
				blockOffset,
				blockSize,
				bufferRules))
			{
				return false;
			}

			var readType = surrogateMap.TryGetValue(valueType, out var surrogateType)
				? surrogateType
				: valueType;

			try
			{
				var xmlSerializer = new XmlSerializer(readType);

				using (var stringReader = new StringReader(xml))
				{
					valueObject = xmlSerializer.Deserialize(stringReader);
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"XML BLOCK DESERIALIZATION FAILED FOR {readType.Name}: {exception.Message}");

				return false;
			}

			if (readType != valueType)
			{
				if (!TryMapFromSurrogate(valueObject, out var dto))
				{
					return false;
				}

				valueObject = dto;
			}

			return true;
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

#endif
