using System;

using HereticalSolutions.Logging;

using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// JSON format serializer (Newtonsoft, AOT variant). TypeNameHandling.Auto +
	/// custom binder with logged unknown-type failure + StringEnumConverter.
	/// Populate uses
	/// <see cref="JsonConvert.PopulateObject(string, object, Newtonsoft.Json.JsonSerializerSettings)"/>
	/// and returns true on success.
	/// </summary>
	public partial class JSONSerializer
		: IFormatSerializer,
		  IStringFormat
	{
		private readonly JsonSerializerSettings writeSerializerSettings;

		private readonly JsonSerializerSettings readSerializerSettings;

		private readonly ILogger logger;

		public JSONSerializer(
			ILogger logger = null)
		{
			this.logger = logger;

			writeSerializerSettings = new JsonSerializerSettings
			{
				TypeNameHandling = TypeNameHandling.Auto,
				ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
				NullValueHandling = NullValueHandling.Ignore,
				DateFormatHandling = DateFormatHandling.MicrosoftDateFormat
			};

			writeSerializerSettings.Converters.Add(
				new Newtonsoft.Json.Converters.StringEnumConverter());

			readSerializerSettings = new JsonSerializerSettings
			{
				TypeNameHandling = TypeNameHandling.Auto,
				SerializationBinder = new JsonSerializationBinder(
					new DefaultSerializationBinder()),
				ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
				DateFormatHandling = DateFormatHandling.MicrosoftDateFormat
			};

			readSerializerSettings.Converters.Add(
				new Newtonsoft.Json.Converters.StringEnumConverter());
		}

		#region IFormat

		/// <inheritdoc/>
		public bool IsSequential => false;

		/// <inheritdoc/>
		public bool CanHandleObjects => true;

		/// <inheritdoc/>
		public bool CanHandleTypes => true;

		/// <inheritdoc/>
		public bool CanHandleNull => true;

		/// <inheritdoc/>
		public bool CanHandleCollections => true;

		/// <inheritdoc/>
		public bool CanHandleDateTime => true;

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
			var json = JsonConvert.SerializeObject(
				valueObject,
				valueType,
				writeSerializerSettings);

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						json);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					json);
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
					out var json))
			{
				return false;
			}

			try
			{
				valueObject = JsonConvert.DeserializeObject(
					json,
					valueType,
					readSerializerSettings);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"JSON DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!context
				.DataConverter
				.ReadAndConvert<string>(
					dataConversionContext,
					out var json))
			{
				return false;
			}

			try
			{
				JsonConvert.PopulateObject(
					json,
					value,
					readSerializerSettings);

				// Populate returns true on success
				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"JSON POPULATE FAILED FOR {typeof(TValue).Name}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		public bool Populate(
			FormatContext context,
			Type valueType,
			object valueObject)
		{
			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (!context
				.DataConverter
				.ReadAndConvert<string>(
					dataConversionContext,
					out var json))
			{
				return false;
			}

			try
			{
				JsonConvert.PopulateObject(
					json,
					valueObject,
					readSerializerSettings);

				// Populate returns true on success
				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"JSON POPULATE FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}
		}

		#endregion

		#endregion
	}
}
