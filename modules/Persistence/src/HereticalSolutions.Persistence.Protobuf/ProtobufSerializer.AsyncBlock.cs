using System;
using System.IO;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.Protobuf
{
	/// <summary>
	/// Async-block variant of <see cref="ProtobufSerializer"/>.
	/// </summary>
	public partial class ProtobufSerializer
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

			if (!(context.DataConverter is IAsyncBlockDataConverter asyncBlockConverter))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"CONVERTER {context.DataConverter.GetType().Name} DOES NOT SUPPORT ASYNC BLOCK OPERATIONS");

				return false;
			}

			return await asyncBlockConverter.ConvertAndWriteBlockAsync<byte[]>(
				dataConversionContext,
				bytes,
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

			var (readOk, bytes) = await asyncBlockConverter.ReadAndConvertBlockAsync<byte[]>(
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
					.LogError($"PROTOBUF ASYNC BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
