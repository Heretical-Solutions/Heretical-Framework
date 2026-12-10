using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// <see cref="ITransferStorage"/> over a single async <see cref="FileStream"/>
	/// opened with <see cref="FileShare.Read"/>; positional writes are serialized
	/// through one <see cref="SemaphoreSlim"/> (spec §4.4, caveat "single-stream
	/// disk writes"). Pre-allocation failure downgrades to grow-as-written and is
	/// never fatal (R6).
	/// </summary>
	public sealed class PositionalFileStorage : ITransferStorage
	{
		private readonly ILogger logger;

		private readonly SemaphoreSlim writeSemaphore = new SemaphoreSlim(1, 1);

		private FileStream stream;

		private string path;

		private long length;

		private bool growAsWritten;

		/// <summary>Creates the storage. The logger may be null (logging is skipped then).</summary>
		public PositionalFileStorage(ILogger logger = null)
		{
			this.logger = logger;
		}

		/// <summary>Path of the currently open file; null before <see cref="Open"/>.</summary>
		public string Path
		{
			get { return path; }
		}

		/// <summary>
		/// True when pre-allocation failed at <see cref="Open"/> and the file grows
		/// as chunks are written instead (R6 downgrade).
		/// </summary>
		public bool GrowAsWritten
		{
			get { return growAsWritten; }
		}

		/// <inheritdoc/>
		public bool IsOpen
		{
			get { return stream != null; }
		}

		/// <inheritdoc/>
		public long Length
		{
			get { return length; }
		}

		/// <inheritdoc/>
		public void Open(string filePath, long preallocateLength = -1)
		{
			if (stream != null)
				throw new InvalidOperationException(
					"PositionalFileStorage is already open. Dispose before reopening.");

			if (string.IsNullOrEmpty(filePath))
				throw new ArgumentException(
					"Destination path is null or empty.", nameof(filePath));

			path = filePath;

			string directory = System.IO.Path.GetDirectoryName(
				System.IO.Path.GetFullPath(filePath));

			if (!string.IsNullOrEmpty(directory))
				Directory.CreateDirectory(directory);

			stream = new FileStream(
				filePath,
				FileMode.OpenOrCreate,
				FileAccess.ReadWrite,
				FileShare.Read,
				bufferSize: 8192,
				useAsync: true);

			length = stream.Length;

			if (preallocateLength >= 0)
			{
				try
				{
					stream.SetLength(preallocateLength);

					length = preallocateLength;
				}
				catch (Exception exception)
				{
					// R6: pre-allocation may fail on exotic filesystems (FAT32,
					// network drives without sparse-file support). Downgrade to
					// grow-as-written; this is never fatal.
					growAsWritten = true;

					logger?.LogWarning(
						$"[FileTransferV2] Pre-allocation to {preallocateLength} bytes " +
						$"failed for '{filePath}' ({exception.GetType().Name}: {exception.Message}); " +
						"falling back to grow-as-written.");
				}
			}
		}

		/// <inheritdoc/>
		public async Task WriteAsync(long offset, byte[] buffer, int count, CancellationToken ct)
		{
			ValidateOpen();

			if (buffer == null)
				throw new ArgumentNullException(nameof(buffer));

			if (offset < 0)
				throw new ArgumentOutOfRangeException(nameof(offset), "Offset must be non-negative.");

			if (count < 0 || count > buffer.Length)
				throw new ArgumentOutOfRangeException(nameof(count), "Count is outside the buffer.");

			if (count == 0)
				return;

			await writeSemaphore.WaitAsync(ct).ConfigureAwait(false);

			try
			{
				stream.Position = offset;

				await stream.WriteAsync(buffer, 0, count, ct).ConfigureAwait(false);

				long end = offset + count;

				if (end > length)
					length = end;
			}
			finally
			{
				writeSemaphore.Release();
			}
		}

		/// <inheritdoc/>
		public void EnsureLength(long newLength)
		{
			ValidateOpen();

			if (newLength < 0)
				throw new ArgumentOutOfRangeException(nameof(newLength), "Length must be non-negative.");

			writeSemaphore.Wait();

			try
			{
				if (newLength > length)
				{
					stream.SetLength(newLength);

					length = newLength;
				}
			}
			finally
			{
				writeSemaphore.Release();
			}
		}

		/// <inheritdoc/>
		public void TrimTo(long newLength)
		{
			ValidateOpen();

			if (newLength < 0)
				throw new ArgumentOutOfRangeException(nameof(newLength), "Length must be non-negative.");

			writeSemaphore.Wait();

			try
			{
				if (newLength != length)
				{
					stream.SetLength(newLength);

					length = newLength;
				}
			}
			finally
			{
				writeSemaphore.Release();
			}
		}

		/// <inheritdoc/>
		public void HardFlush()
		{
			ValidateOpen();

			writeSemaphore.Wait();

			try
			{
				stream.Flush(flushToDisk: true);
			}
			finally
			{
				writeSemaphore.Release();
			}
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (stream != null)
			{
				writeSemaphore.Wait();

				try
				{
					stream.Flush();

					stream.Dispose();

					stream = null;
				}
				finally
				{
					writeSemaphore.Release();
				}
			}
		}

		private void ValidateOpen()
		{
			if (stream == null)
				throw new InvalidOperationException(
					"PositionalFileStorage is not open. Call Open() first.");
		}
	}
}
