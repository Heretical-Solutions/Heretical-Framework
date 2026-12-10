using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async-block variant of <see cref="SequentialBinaryFormatSerializer"/>.
	/// </summary>
	public partial class SequentialBinaryFormatSerializer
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
			if (!(context.Medium is IMediumWithStream mediumWithStream))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("MEDIUM IS NOT IMediumWithStream");

				return false;
			}

			var stream = mediumWithStream.Stream;

			if (stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NULL OR NOT WRITABLE");

				return false;
			}

			if (stream.CanSeek)
			{
				stream.Position = blockOffset;
			}

			var writer = new BinaryWriter(
				stream,
				Encoding.UTF8,
				leaveOpen: true);

			try
			{
				return WriteValue(
					writer,
					valueType,
					valueObject);
			}
			finally
			{
				writer.Flush();

				if (stream.CanSeek)
				{
					await stream.FlushAsync();
				}
			}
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

			return (success, success ? (TValue)(object)valueObject : default);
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
			if (!(context.Medium is IMediumWithStream mediumWithStream))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("MEDIUM IS NOT IMediumWithStream");

				return (false, default);
			}

			var stream = mediumWithStream.Stream;

			if (stream == null || !stream.CanRead)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NULL OR NOT READABLE");

				return (false, default);
			}

			if (stream.CanSeek)
			{
				stream.Position = blockOffset;
			}

			var reader = new BinaryReader(
				stream,
				Encoding.UTF8,
				leaveOpen: true);

			var success = ReadValue(
				reader,
				valueType,
				out var valueObject);

			return (success, valueObject);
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
