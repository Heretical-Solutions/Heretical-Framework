using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

using CsvHelper;
using CsvHelper.Configuration;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.CSV
{
	/// <summary>
	/// Async variant of <see cref="CSVSerializer"/>. CSV serialization is sync
	/// CPU work; the async edge is the converter/medium IO.
	/// </summary>
	public partial class CSVSerializer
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
			string csv;

			try
			{
				var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
				{
					HasHeaderRecord = includeHeader,

					// The framework's DTOs use public fields, not properties
					MemberTypes = CsvHelper.Configuration.MemberTypes.Fields
						| CsvHelper.Configuration.MemberTypes.Properties
				};

				using (var stringWriter = new StringWriter())
				using (var csvWriter = new CsvWriter(stringWriter, configuration))
				{
					if (valueObject is System.Collections.IEnumerable enumerable
						&& !(valueObject is string))
					{
						csvWriter.WriteRecords(enumerable);
					}
					else
					{
						csvWriter.WriteHeader(valueType);

						csvWriter.NextRecord();

						csvWriter.WriteRecord(valueObject);

						csvWriter.NextRecord();
					}

					// Flush the writer before reading the string — otherwise the
					// data row may still be buffered
					csvWriter.Flush();

					stringWriter.Flush();

					csv = stringWriter.ToString();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CSV SERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
						csv,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<string>(
					dataConversionContext,
					csv,
					asyncContext);
			}

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						csv);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					csv);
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

			string csv;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				var (readOk, readCsv) = await asyncConverter.ReadAndConvertAsync<string>(
					dataConversionContext,
					asyncContext);

				if (!readOk)
				{
					return (false, default);
				}

				csv = readCsv;
			}
			else
			{
				if (!context
					.DataConverter
					.ReadAndConvert<string>(
						dataConversionContext,
						out csv))
				{
					return (false, default);
				}
			}

			try
			{
				var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
				{
					HasHeaderRecord = includeHeader,

					// The framework's DTOs use public fields, not properties
					MemberTypes = CsvHelper.Configuration.MemberTypes.Fields
						| CsvHelper.Configuration.MemberTypes.Properties
				};

				object valueObject;

				using (var stringReader = new StringReader(csv))
				using (var csvReader = new CsvReader(stringReader, configuration))
				{
					if (valueType != typeof(string)
						&& typeof(System.Collections.IEnumerable).IsAssignableFrom(valueType))
					{
						var elementType = valueType.IsArray
							? valueType.GetElementType()
							: (valueType.IsGenericType
								? valueType.GetGenericArguments()[0]
								: typeof(object));

						var records = new List<object>();

						foreach (var record in csvReader.GetRecords(elementType))
						{
							records.Add(record);
						}

						if (valueType.IsArray)
						{
							var array = Array.CreateInstance(elementType, records.Count);

							for (int i = 0; i < records.Count; i++)
							{
								array.SetValue(records[i], i);
							}

							valueObject = array;
						}
						else
						{
							var listType = typeof(List<>).MakeGenericType(elementType);

							var list = (System.Collections.IList)Activator.CreateInstance(listType);

							foreach (var record in records)
							{
								list.Add(record);
							}

							valueObject = list;
						}
					}
					else
					{
						csvReader.Read();

						csvReader.ReadHeader();

						csvReader.Read();

						valueObject = csvReader.GetRecord(valueType);
					}
				}

				return (true, valueObject);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CSV DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return (false, default);
			}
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
