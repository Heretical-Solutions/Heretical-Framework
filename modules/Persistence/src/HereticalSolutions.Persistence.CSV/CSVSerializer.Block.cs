using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

using CsvHelper;
using CsvHelper.Configuration;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.CSV
{
	/// <summary>
	/// Block variant of <see cref="CSVSerializer"/>. Whole-DTO serialized to a
	/// string, then written into the block window.
	/// </summary>
	public partial class CSVSerializer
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
				csv,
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
				out var csv,
				blockOffset,
				blockSize,
				bufferRules))
			{
				return false;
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

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"CSV BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
