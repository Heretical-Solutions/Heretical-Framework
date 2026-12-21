using System;
using System.IO;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Protobuf
{
	/// <summary>
	/// Async variant of <see cref="ProtobufSerializer"/>. Protobuf serialization
	/// is sync CPU work; the async edge is the converter/medium IO.
	/// </summary>
	public partial class ProtobufSerializer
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
			byte[] bytes;

			try
			{
				using (var memoryStream = new MemoryStream())
				{
					ProtoBuf.Serializer.Serialize(
						memoryStream,
						valueObject);

					bytes = memoryStream.ToArray();
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"PROTOBUF SERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}

			var dataConversionContext = new DataConversionContext(
				context.Medium,
				context.Arguments);

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				if (context.Arguments?.Has<IAppendArgument>() ?? false)
				{
					return await asyncConverter.ConvertAndAppendAsync<byte[]>(
						dataConversionContext,
						bytes,
						asyncContext);
				}

				return await asyncConverter.ConvertAndWriteAsync<byte[]>(
					dataConversionContext,
					bytes,
					asyncContext);
			}

			if (context.Arguments?.Has<IAppendArgument>() ?? false)
			{
				return context
					.DataConverter
					.ConvertAndAppend<byte[]>(
						dataConversionContext,
						bytes);
			}

			return context
				.DataConverter
				.ConvertAndWrite<byte[]>(
					dataConversionContext,
					bytes);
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

			byte[] bytes;

			if (context.DataConverter is IAsyncDataConverter asyncConverter)
			{
				var (readOk, readBytes) = await asyncConverter.ReadAndConvertAsync<byte[]>(
					dataConversionContext,
					asyncContext);

				if (!readOk)
				{
					return (false, default);
				}

				bytes = readBytes;
			}
			else
			{
				if (!context
					.DataConverter
					.ReadAndConvert<byte[]>(
						dataConversionContext,
						out bytes))
				{
					return (false, default);
				}
			}

			try
			{
				using (var memoryStream = new MemoryStream(bytes))
				{
					var valueObject = ProtoBuf.Serializer.Deserialize(
						valueType,
						memoryStream);

					return (true, valueObject);
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"PROTOBUF DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
