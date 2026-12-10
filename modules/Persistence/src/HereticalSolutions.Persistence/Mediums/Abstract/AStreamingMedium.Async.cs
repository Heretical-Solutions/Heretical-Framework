using System;
using System.IO;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="AStreamingMedium{TStream}"/> — handwritten.
	/// Uses <see cref="Stream.CopyToAsync"/> / async writes where the stream
	/// supports them.
	/// </summary>
	public abstract partial class AStreamingMedium<TStream>
		: IAsyncSerializationMedium
	{
		#region IAsyncSerializationMedium

		#region Read

		/// <inheritdoc/>
		public async Task<(bool, TValue)> ReadAsync<TValue>(
			AsyncExecutionContext asyncContext)
		{
			var (success, valueObject) = await ReadAsync(
				typeof(TValue),
				asyncContext);

			return (success, success ? (TValue)valueObject : default);
		}

		/// <inheritdoc/>
		public async Task<(bool, object)> ReadAsync(
			Type valueType,
			AsyncExecutionContext asyncContext)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"STREAM MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return (false, default);
			}

			if (!StreamOpen || stream == null || !stream.CanRead)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR READING");

				return (false, default);
			}

			using (var memoryStream = new MemoryStream())
			{
				await stream.CopyToAsync(memoryStream);

				return (true, (object)memoryStream.ToArray());
			}
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public async Task<bool> WriteAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			return await WriteAsync(
				typeof(TValue),
				value,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> WriteAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"STREAM MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			if (!StreamOpen || stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR WRITING");

				return false;
			}

			var bytes = (byte[])valueObject;

			await stream.WriteAsync(bytes, 0, bytes.Length);

			if (FlushAutomatically)
			{
				await stream.FlushAsync();
			}

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public async Task<bool> AppendAsync<TValue>(
			TValue value,
			AsyncExecutionContext asyncContext)
		{
			return await AppendAsync(
				typeof(TValue),
				value,
				asyncContext);
		}

		/// <inheritdoc/>
		public async Task<bool> AppendAsync(
			Type valueType,
			object valueObject,
			AsyncExecutionContext asyncContext)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"STREAM MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			if (!StreamOpen || stream == null || !stream.CanWrite)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("STREAM IS NOT OPEN FOR APPENDING");

				return false;
			}

			stream.Position = stream.Length;

			var bytes = (byte[])valueObject;

			await stream.WriteAsync(bytes, 0, bytes.Length);

			if (FlushAutomatically)
			{
				await stream.FlushAsync();
			}

			return true;
		}

		#endregion

		#endregion
	}
}
