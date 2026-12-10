using System;

using HereticalSolutions.Logging;

using Newtonsoft.Json;


namespace HereticalSolutions.Persistence.JSON
{
	/// <summary>
	/// Block variant of <see cref="JSONSerializer"/>. Whole-DTO + block: serialize to a string, then write the string into the block
	/// window via the block converter/medium.
	/// </summary>
	public partial class JSONSerializer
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
			var json = JsonConvert.SerializeObject(
				valueObject,
				valueType,
				writeSerializerSettings);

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
				json,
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
				out var json,
				blockOffset,
				blockSize,
				bufferRules))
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
					.LogError($"JSON BLOCK DESERIALIZATION FAILED FOR {valueType.Name}: {exception.Message}");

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
			if (!DeserializeBlock<TValue>(
				context,
				out var freshValue,
				blockOffset,
				blockSize,
				bufferRules))
			{
				return false;
			}

			try
			{
				JsonConvert.PopulateObject(
					JsonConvert.SerializeObject(freshValue, writeSerializerSettings),
					value,
					readSerializerSettings);

				// Populate returns true on success
				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"JSON BLOCK POPULATE FAILED FOR {typeof(TValue).Name}: {exception.Message}");

				return false;
			}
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
			if (!DeserializeBlock(
				context,
				valueType,
				out var freshObject,
				blockOffset,
				blockSize,
				bufferRules))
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
					.LogError($"JSON BLOCK POPULATE FAILED FOR {valueType.Name}: {exception.Message}");

				return false;
			}
		}

		#endregion

		#endregion
	}
}
