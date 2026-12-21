using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.YAML
{
	/// <summary>
	/// Async variant of <see cref="YAMLSerializer"/>. YAML serialization is sync
	/// CPU work; the async edge is the converter/medium IO.
	/// </summary>
	public partial class YAMLSerializer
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
			var yaml = yamlSerializer.Serialize(
				valueObject,
				valueType);

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (context.Arguments?.Has<IAppendArgument>() ?? false)
				{
					return await asyncConverter.ConvertAndAppendAsync<string>(
						dataConversionContext,
						yaml,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<string>(
					dataConversionContext,
					yaml,
					asyncContext);
			}

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<string>(
						dataConversionContext,
						yaml);
			}

			return context
				.DataConverter
				.ConvertAndWrite<string>(
					dataConversionContext,
					yaml);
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

			string yaml;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				var (readOk, readYaml) = await asyncConverter.ReadAndConvertAsync<string>(
					dataConversionContext,
					asyncContext);

				if (!readOk)
				{
					return (false, default);
				}

				yaml = readYaml;
			}
			else
			{
				if (!context
					.DataConverter
					.ReadAndConvert<string>(
						dataConversionContext,
						out yaml))
				{
					return (false, default);
				}
			}

			try
			{
				var valueObject = yamlDeserializer.Deserialize(
					yaml,
					valueType);

				return (true, valueObject);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"YAML DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
