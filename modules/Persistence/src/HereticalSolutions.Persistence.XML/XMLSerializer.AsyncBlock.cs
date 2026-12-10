#if XML_SUPPORT

using System;
using System.IO;
using System.Threading.Tasks;
using System.Xml.Serialization;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence.XML
{
	/// <summary>
	/// Async-block variant of <see cref="XMLSerializer"/>.
	/// </summary>
	public partial class XMLSerializer
		: IAsyncBlockFormatSerializer
	{
		#region IAsyncBlockFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			return await SerializeBlockAsync(
				context,
				typeof(TValue),
				value,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeBlockAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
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

			if (!(context.DataConverter is IAsyncBlockDataConverter asyncBlockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return false;
			}

			return await asyncBlockConverter.ConvertAndWriteBlockAsync<string>(
				dataConversionContext,
				xml,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeBlockAsync<TValue>(
			FormatContext context,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var (success, valueObject) = await DeserializeBlockAsync(
				context,
				typeof(TValue),
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			return (success, success ? (TValue)valueObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeBlockAsync(
			FormatContext context,
			Type valueType,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!(context.DataConverter is IAsyncBlockDataConverter asyncBlockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return (false, default);
			}

			var (readOk, xml) = await asyncBlockConverter.ReadAndConvertBlockAsync<string>(
				dataConversionContext,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			if (!readOk)
			{
				return (false, default);
			}

			var readType = surrogateMap.TryGetValue(valueType, out var surrogateType)
				? surrogateType
				: valueType;

			object valueObject;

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
					.LogError($"XML ASYNC BLOCK DESERIALIZATION FAILED FOR {readType.Name}: {exception.Message}");

				return (false, default);
			}

			if (readType != valueType)
			{
				if (!TryMapFromSurrogate(valueObject, out var dto))
				{
					return (false, default);
				}

				valueObject = dto;
			}

			return (true, valueObject);
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var (success, _) = await DeserializeBlockAsync<TValue>(
				context,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			return success;
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateBlockAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext,
			int blockOffset = 0,
			int blockSize = -1,
			EBufferRulesOfOperation bufferRules =
				EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS)
		{
			var (success, _) = await DeserializeBlockAsync(
				context,
				valueType,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			return success;
		}

		#endregion

		#endregion
	}
}

#endif
