using System;
using System.IO;
using System.IO.IsolatedStorage;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Isolated storage medium: an <see cref="IsolatedStorageFileStream"/>-backed
	/// byte[] medium. Desktop-only (guarded by platform availability of
	/// IsolatedStorage).
	/// </summary>
	public class IsolatedStorageMedium
		: HereticalSolutions.Persistence.AStreamingMedium<IsolatedStorageFileStream>,
		  IHasIODestination
	{
		private readonly bool flushAutomatically;

		/// <summary>The file path within the isolated store.</summary>
		public string FullPath { get; private set; }

		private IsolatedStorageFile isolatedStorageFile;

		/// <summary>The isolated store.</summary>
		public IsolatedStorageFile IsolatedStorageFile => isolatedStorageFile;

		/// <summary>The open stream.</summary>
		public IsolatedStorageFileStream FileStream => stream;

		public IsolatedStorageMedium(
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
			EnsureIsolatedStorageFile();

			if (!IODestinationExists())
			{
				isolatedStorageFile.CreateFile(FullPath).Dispose();
			}
		}

		/// <inheritdoc/>
		public bool IODestinationExists()
		{
			EnsureIsolatedStorageFile();

			return isolatedStorageFile.FileExists(FullPath);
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
			EnsureIsolatedStorageFile();

			if (isolatedStorageFile.FileExists(FullPath))
			{
				isolatedStorageFile.DeleteFile(FullPath);
			}
		}

		#endregion

		#region Stream primitives

		/// <inheritdoc/>
		protected override bool OpenReadStream(
			out IsolatedStorageFileStream dataStream)
		{
			dataStream = default;

			try
			{
				EnsureIsolatedStorageFile();

				dataStream = new IsolatedStorageFileStream(
					FullPath,
					FileMode.Open,
					FileAccess.Read,
					FileShare.Read,
					isolatedStorageFile);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN ISOLATED STORAGE READ STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		protected override bool OpenWriteStream(
			out IsolatedStorageFileStream dataStream)
		{
			dataStream = default;

			try
			{
				EnsureIsolatedStorageFile();

				dataStream = new IsolatedStorageFileStream(
					FullPath,
					FileMode.Create,
					FileAccess.Write,
					FileShare.None,
					isolatedStorageFile);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN ISOLATED STORAGE WRITE STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		/// <inheritdoc/>
		protected override bool OpenAppendStream(
			out IsolatedStorageFileStream dataStream)
		{
			dataStream = default;

			try
			{
				EnsureIsolatedStorageFile();

				dataStream = new IsolatedStorageFileStream(
					FullPath,
					FileMode.Append,
					FileAccess.Write,
					FileShare.None,
					isolatedStorageFile);

				return true;
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"FAILED TO OPEN ISOLATED STORAGE APPEND STREAM: {FullPath}: {exception.Message}");

				return false;
			}
		}

		#endregion

		private void EnsureIsolatedStorageFile()
		{
			if (isolatedStorageFile == null)
			{
				isolatedStorageFile = IsolatedStorageFile.GetUserStoreForAssembly();
			}
		}
	}
}
