using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

using Newtonsoft.Json;


namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// Async variant of <see cref="JSONSerializer"/>. JSON serialization is sync
	/// CPU work; the async edge is the converter/medium IO.
	/// </summary>
	public partial class JSONSerializer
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
			var json = JsonConvert.SerializeObject(
				valueObject,
				valueType,
				writeSerializerSettings);

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (context.Arguments?.Has<IAppendArgument>() ?? false)
				{
					return await asyncConverter.ConvertAndAppendAsync<string>(
						dataConversionContext,
						json,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<string>(
					dataConversionContext,
					json,
					asyncContext);
			}

			// Sync converter pass-through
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

			string json;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				var (readOk, readJson) = await asyncConverter.ReadAndConvertAsync<string>(
					dataConversionContext,
					asyncContext);

				if (!readOk)
				{
					return (false, default);
				}

				json = readJson;
			}
			else
			{
				if (!context
					.DataConverter
					.ReadAndConvert<string>(
						dataConversionContext,
						out json))
				{
					return (false, default);
				}
			}

			try
			{
				var valueObject = JsonConvert.DeserializeObject(
					json,
					valueType,
					readSerializerSettings);

				return (true, valueObject);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"JSON DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
			var (success, valueObject) = await DeserializeAsync(
				context,
				typeof(TValue),
				asyncContext);

			if (!success)
			{
				return false;
			}

			try
			{
				JsonConvert.PopulateObject(
					JsonConvert.SerializeObject(valueObject, writeSerializerSettings),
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
		public async Task<bool> PopulateAsync(
			FormatContext context,
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			var (success, freshObject) = await DeserializeAsync(
				context,
				valueType,
				asyncContext);

			if (!success)
			{
				return false;
			}

			try
			{
				JsonConvert.PopulateObject(
					JsonConvert.SerializeObject(freshObject, writeSerializerSettings),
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
