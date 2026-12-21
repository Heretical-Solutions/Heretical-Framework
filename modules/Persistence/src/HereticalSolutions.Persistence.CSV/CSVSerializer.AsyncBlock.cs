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
	/// Async-block variant of <see cref="CSVSerializer"/>.
	/// </summary>
	public partial class CSVSerializer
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
				csv,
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

			var (readOk, csv) = await asyncBlockConverter.ReadAndConvertBlockAsync<string>(
				dataConversionContext,
				asyncContext,
				blockOffset,
				blockSize,
				bufferRules);

			if (!readOk)
			{
				return (false, default);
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
					.LogError($"CSV ASYNC BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return (false, default);
			}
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
