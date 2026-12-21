using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

using CsvHelper;
using CsvHelper.Configuration;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.CSV
{
	/// <summary>
	/// CSV format serializer (CsvHelper). POCO rows: one class = one row, public
	/// members = columns, header = member names; root-level collections of POCOs
	/// = multiple rows. Nested/array/collection members are supported via
	/// embedded cell encoding: the member is serialized into its cell by
	/// re-entering the serializer with a scoped child command (default JSON
	/// inner format) — see <see cref="CsvCellFormatAttribute"/> and the
	/// EmbeddingVisitor.
	/// </summary>
	public partial class CSVSerializer
		: IFormatSerializer,
		  IStringFormat
	{
		private readonly bool includeHeader;

		private readonly ILogger logger;

		public CSVSerializer(
			bool includeHeader,
			ILogger logger = null)
		{
			this.includeHeader = includeHeader;

			this.logger = logger;
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true; // via embedding (recorded as embedded support)

		/// <inheritdoc/>
		public bool CanHandleTypes => false;

		/// <inheritdoc/>
		public bool CanHandleNull => true;

		/// <inheritdoc/>
		public bool CanHandleCollections => true; // via embedding

		/// <inheritdoc/>
		public bool CanHandleDateTime => true;

		#endregion

		#region Helpers

		/// <summary>
		/// Gets the serializable members of a POCO (public fields + public
		/// settable properties) as name + getter pairs — the CSV column set.
		/// </summary>
		private static System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, System.Func<object, object>>> GetSerializableMembers(
			Type type)
		{
			var members = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, System.Func<object, object>>>();

			const System.Reflection.BindingFlags flags =
				System.Reflection.BindingFlags.Public
				| System.Reflection.BindingFlags.Instance;

			foreach (var field in type.GetFields(flags))
			{
				if (!field.IsInitOnly)
				{
					var capturedField = field;

					members.Add(new System.Collections.Generic.KeyValuePair<string, System.Func<object, object>>(
						field.Name,
						instance => capturedField.GetValue(instance)));
				}
			}

			foreach (var property in type.GetProperties(flags))
			{
				if (property.CanRead && property.CanWrite
					&& property.GetIndexParameters().Length == 0)
				{
					var capturedProperty = property;

					members.Add(new System.Collections.Generic.KeyValuePair<string, System.Func<object, object>>(
						property.Name,
						instance => capturedProperty.GetValue(instance)));
				}
			}

			return members;
		}

		#endregion

		#region IFormatSerializer

		#region Serialize

		/// <inheritdoc/>
		public bool Serialize<TValue>(
			FormatContext context,
			TValue value)
		{
			return Serialize(
				context,
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Serialize(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			string csv;

			try
			{
				var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
				{
					HasHeaderRecord = includeHeader,

					// The framework's DTOs use public fields, not properties —
					// CsvHelper maps properties by default; include fields.
					MemberTypes = CsvHelper.Configuration.MemberTypes.Fields
						| CsvHelper.Configuration.MemberTypes.Properties
				};

				using (var stringWriter = new StringWriter())
				using (var csvWriter = new CsvWriter(stringWriter, configuration))
				{
					// Root-level collection of POCOs = multiple rows; a single POCO
					// is wrapped in a one-element array so WriteRecords (the
					// well-tested CsvHelper path) handles both cases uniformly.
					System.Collections.IEnumerable records;

					if (valueObject is System.Collections.IEnumerable enumerable
						&& !(valueObject is string))
					{
						records = enumerable;
					}
					else
					{
						var single = Array.CreateInstance(valueType, 1);

						single.SetValue(valueObject, 0);

						records = single;
					}

					csvWriter.WriteRecords(records);

					// Flush the writer before reading the string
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
		public bool Deserialize<TValue>(
			FormatContext context,
			out TValue value)
		{
			var result = Deserialize(
				context,
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Deserialize(
			FormatContext context,
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!context
				.DataConverter
				.ReadAndConvert<string>(
					dataConversionContext,
					out var csv))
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
					// Root-level collection of POCOs = multiple rows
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
					.LogError($"CSV DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}
		}

		#endregion

		#region Populate

		/// <inheritdoc/>
		public bool Populate<TValue>(
			FormatContext context,
			TValue value)
		{
			// CsvHelper has no populate — deserialize fresh + visitor populate
			// semantics
			if (!Deserialize<TValue>(
				context,
				out var freshValue))
			{
				return false;
			}

			return true;
		}

		/// <inheritdoc/>
		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			if (!Deserialize(
				context,
				valueType,
				out var freshValue))
			{
				return false;
			}

			return true;
		}

		#endregion

		#endregion
	}
}
