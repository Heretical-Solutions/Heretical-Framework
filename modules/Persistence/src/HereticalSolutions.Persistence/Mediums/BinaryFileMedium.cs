using System;
using System.IO;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Binary file medium: whole-file byte[] IO via
	/// <see cref="File.ReadAllBytes"/>/<see cref="File.WriteAllBytes"/>. Accepts
	/// only <see cref="byte"/>[].
	/// </summary>
	public partial class BinaryFileMedium
		: ISerializationMedium,
		  IMediumWithTypeFilter,
		  IHasIODestination
	{
		private readonly ILogger logger;

		/// <summary>The file path.</summary>
		public string FullPath { get; private set; }

		public BinaryFileMedium(
			string fullPath,
			ILogger logger = null)
		{
			FullPath = fullPath;

			this.logger = logger;
		}

		#region ISerializationMedium

		#region Read

		/// <inheritdoc/>
		public bool Read<TValue>(
			out TValue value)
		{
			var result = Read(
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool Read(
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"BINARY FILE MEDIUM CANNOT READ TYPE: {valueType.Name}");

				return false;
			}

			if (!File.Exists(FullPath))
			{
				logger?
					.Prepare(GetType(), ESeverity.WARNING)
					.LogWarning($"FILE DOES NOT EXIST: {FullPath}");

				return false;
			}

			valueObject = File.ReadAllBytes(FullPath);

			return true;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool Write<TValue>(
			TValue value)
		{
			return Write(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Write(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"BINARY FILE MEDIUM CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			EnsureIODestinationExists();

			File.WriteAllBytes(
				FullPath,
				(byte[])valueObject);

			return true;
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool Append<TValue>(
			TValue value)
		{
			return Append(
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool Append(
			Type valueType,
			object valueObject)
		{
			if (valueType != typeof(byte[]))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"BINARY FILE MEDIUM CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			EnsureIODestinationExists();

			using (var stream = new FileStream(
				FullPath,
				FileMode.Append,
				FileAccess.Write,
				FileShare.None))
			{
				var bytes = (byte[])valueObject;

				stream.Write(bytes, 0, bytes.Length);
			}

			return true;
		}

		#endregion

		#endregion

		#region IMediumWithTypeFilter

		/// <inheritdoc/>
		public bool AllowsType<TValue>()
		{
			return typeof(TValue) == typeof(byte[]);
		}

		/// <inheritdoc/>
		public bool AllowsType(
			Type valueType)
		{
			return valueType == typeof(byte[]);
		}

		#endregion

		#region IHasIODestination

		/// <inheritdoc/>
		public void EnsureIODestinationExists()
		{
			var directory = Path.GetDirectoryName(FullPath);

			if (!string.IsNullOrEmpty(directory)
				&& !Directory.Exists(directory))
			{
				Directory.CreateDirectory(directory);
			}

			if (!File.Exists(FullPath))
			{
				File.Create(FullPath).Dispose();
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			return File.Exists(FullPath);
		}

		/// <inheritdoc/>
		public void CreateIODestination()
		{
			EnsureIODestinationExists();
		}

		/// <inheritdoc/>
		public void EraseIODestination()
		{
			if (File.Exists(FullPath))
			{
				File.Delete(FullPath);
			}
		}

		#endregion
	}
}
