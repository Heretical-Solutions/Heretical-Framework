using System;
using System.IO;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.Logging;


namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Async variant of <see cref="TextFileMedium"/> — genuinely async file IO
	/// (<see cref="File.ReadAllTextAsync"/> / <see cref="File.WriteAllTextAsync"/>).
	/// </summary>
	public partial class TextFileMedium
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
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"TEXT FILE MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return (false, default);
			}

			if (!File.Exists(FullPath))
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"FILE DOES NOT EXIST: {FullPath}");

				return (false, default);
			}

			var content = await File.ReadAllTextAsync(FullPath);

			return (true, (object)content);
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
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"TEXT FILE MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			EnsureIODestinationExists();

			await File.WriteAllTextAsync(
				FullPath,
				(string)valueObject);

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
			if (valueType != typeof(string))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"TEXT FILE MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			EnsureIODestinationExists();

			await File.AppendAllTextAsync(
				FullPath,
				(string)valueObject);

			return true;
		}

		#endregion

		#endregion
	}
}
