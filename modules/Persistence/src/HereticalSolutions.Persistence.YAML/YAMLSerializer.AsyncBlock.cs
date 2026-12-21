using System;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence.YAML
{
	/// <summary>
	/// Async-block variant of <see cref="YAMLSerializer"/>.
	/// </summary>
	public partial class YAMLSerializer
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
			var yaml = yamlSerializer.Serialize(
				valueObject,
				valueType);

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
				yaml,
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

			var (readOk, yaml) = await asyncBlockConverter.ReadAndConvertBlockAsync<string>(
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
				var valueObject = yamlDeserializer.Deserialize(
					yaml,
					valueType);

				return (true, valueObject);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"YAML ASYNC BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
