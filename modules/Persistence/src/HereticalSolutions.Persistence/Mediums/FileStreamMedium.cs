using System;
using System.IO;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// File stream medium: a <see cref="FileStream"/>-backed byte[] medium.
	/// Rebuilt on <see cref="AStreamingMedium{TStream}"/> —
	/// the 1600-line hand-rolled TextStreamMedium class is replaced by the
	/// shared stream abstraction.
	/// </summary>
	public class FileStreamMedium
		: HereticalSolutions.Persistence.AStreamingMedium<FileStream>,
		  IHasIODestination
	{
		private readonly bool flushAutomatically;

		/// <summary>The file path.</summary>
		public string FullPath { get; private set; }

		/// <summary>The open file stream.</summary>
		public FileStream FileStream => stream;

		public FileStreamMedium(
			string fullPath,
			ILogger logger,
			bool flushAutomatically = true)
			: base(logger)
		{
			FullPath = fullPath;

			this.flushAutomatically = flushAutomatically;
		}

		/// <inheritdoc/>
		public override bool FlushAutomatically => flushAutomatically;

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
				// Courtesy of https://stackoverflow.com/questions/44656364/when-writing-a-txt-file-in-unity-it-says-sharing-violation-on-path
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
			EraseIODestination();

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

		#region Stream primitives

		/// <inheritdoc/>
		protected override bool OpenReadStream(
			out FileStream dataStream)
		{
			dataStream = default;

			try
			{
				dataStream = new FileStream(
					FullPath,
					FileMode.Open,
					FileAccess.Read,
					FileShare.Read);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN READ STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		protected override bool OpenWriteStream(
			out FileStream dataStream)
		{
			dataStream = default;

			try
			{
				dataStream = new FileStream(
					FullPath,
					FileMode.Create,
					FileAccess.Write,
					FileShare.None);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN WRITE STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		protected override bool OpenAppendStream(
			out FileStream dataStream)
		{
			dataStream = default;

			try
			{
				dataStream = new FileStream(
					FullPath,
					FileMode.Append,
					FileAccess.Write,
					FileShare.None);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN APPEND STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		protected override bool OpenReadWriteStream(
			out FileStream dataStream)
		{
			dataStream = default;

			try
			{
				dataStream = new FileStream(
					FullPath,
					FileMode.OpenOrCreate,
					FileAccess.ReadWrite,
					FileShare.None);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN READ+WRITE STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		#endregion
	}
}
