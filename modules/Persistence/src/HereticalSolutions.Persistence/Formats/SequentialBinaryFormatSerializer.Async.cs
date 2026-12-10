using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="SequentialBinaryFormatSerializer"/>. The
	/// BinaryReader/Writer are sync — the async variant wraps medium-level async
	/// stream open/close and does sync IO on the open stream (caveat:
	/// stream IO itself is the async edge).
	/// </summary>
	public partial class SequentialBinaryFormatSerializer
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
