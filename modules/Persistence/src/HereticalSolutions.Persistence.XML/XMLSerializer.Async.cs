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
	/// Async variant of <see cref="XMLSerializer"/>. XML serialization is sync
	/// CPU work; the async edge is the converter/medium IO.
	/// </summary>
	public partial class XMLSerializer
		: IAsyncFormatSerializer
	{
		#region IAsyncFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			return await SerializeAsync(
				context,
				typeof(TValue),
				value,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> SerializeAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			// Map to surrogate if one is registered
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

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (context.Arguments?.Has<IAppendArgument>() ?? false)
				{
					return await asyncConverter.ConvertAndAppendAsync<string>(
						dataConversionContext,
						xml,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<string>(
					dataConversionContext,
					xml,
					asyncContext);
			}

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						xml);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					xml);
		}

		#endregion

		#region Deserialize

		/// <inheritdoc/>
		public async Task<(bool, TValue)> DeserializeAsync<TValue>(
			FormatContext context,
			AsyncExecutionContext asyncContext)
		{
			var (success, valueObject) = await DeserializeAsync(
				context,
				typeof(TValue),
				asyncContext);

			return (success, success ? (TValue)valueObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> DeserializeAsync(
			FormatContext context,
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			string xml;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				var (readOk, readXml) = await asyncConverter.ReadAndConvertAsync<string>(
					dataConversionContext,
					asyncContext);

				if (!readOk)
				{
					return (false, default);
				}

				xml = readXml;
			}
			else
			{
				if (!context
					.DataConverter
					.ReadAndConvert<string>(
						dataConversionContext,
						out xml))
				{
					return (false, default);
				}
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
					.LogError($"XML DESERIALIZATION FAILED FOR {readType.Name}: {exception.Message}");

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
		public async Task<bool> PopulateAsync<TValue>(
			FormatContext context,
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			var (success, _) = await DeserializeAsync<TValue>(
				context,
				asyncContext);

			return success;
		}

		/// <inheritdoc/>
		public async Task<bool> PopulateAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			var (success, _) = await DeserializeAsync(
				context,
				valueType,
				asyncContext);

			return success;
		}

		#endregion

		#endregion
	}
}

#endif
