using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Seekable, readable <see cref="Stream"/> over a remote resource: every
	/// <see cref="Read(byte[], int, int)"/> maps to an HTTP range request through
	/// the injected <see cref="IHttpRangeFetch"/> (sync-over-async — the archive
	/// format's read contract is synchronous).
	///
	/// <b>Latency caveat:</b> every read is a network round-trip. The archive
	/// format's block framing and the directory walk issue several small reads
	/// per logical operation, so mounting and reading through this stream is far
	/// slower than a cached local copy on anything but a fast LAN/local server.
	/// That is why <see cref="RemoteArchiveSource"/> (cache-first) is the
	/// default and this stream backs the opt-in ranged source only.
	/// </summary>
	internal sealed class RemoteRangedStream : Stream
	{
		private readonly IHttpRangeFetch _fetch;

		private readonly Uri _uri;

		private readonly long _length;

		private long _position;

		private bool _disposed;

		public RemoteRangedStream(IHttpRangeFetch fetch, Uri uri, long length)
		{
			_fetch = fetch ?? throw new ArgumentNullException(nameof(fetch));
			_uri = uri ?? throw new ArgumentNullException(nameof(uri));
			_length = length;
			_position = 0;
		}

		/// <inheritdoc/>
		public override bool CanRead
		{
			get { return !_disposed; }
		}

		/// <inheritdoc/>
		public override bool CanSeek
		{
			get { return !_disposed; }
		}

		/// <inheritdoc/>
		public override bool CanWrite
		{
			get { return false; }
		}

		/// <inheritdoc/>
		public override long Length
		{
			get
			{
				ThrowIfDisposed();
				return _length;
			}
		}

		/// <inheritdoc/>
		public override long Position
		{
			get
			{
				ThrowIfDisposed();
				return _position;
			}
			set
			{
				ThrowIfDisposed();

				if (value < 0)
					throw new ArgumentOutOfRangeException(nameof(value));

				_position = value;
			}
		}

		/// <inheritdoc/>
		public override int Read(byte[] buffer, int offset, int count)
		{
			ThrowIfDisposed();

			if (buffer == null)
				throw new ArgumentNullException(nameof(buffer));

			if (offset < 0 || count < 0 || offset + count > buffer.Length)
				throw new ArgumentOutOfRangeException(nameof(offset));

			long remaining = _length - _position;

			if (remaining <= 0 || count == 0)
				return 0;

			if (count > remaining)
				count = (int)remaining;

			// Sync-over-async on a thread-pool thread; no synchronization
			// context exists here to deadlock against.
			byte[] fetched = _fetch.FetchAsync(_uri, _position, count, default)
				.ConfigureAwait(false)
				.GetAwaiter()
				.GetResult();

			if (fetched.Length > count)
				throw new IOException("Range fetch returned more bytes than requested.");

			Array.Copy(fetched, 0, buffer, offset, fetched.Length);

			_position += fetched.Length;

			return fetched.Length;
		}

		/// <inheritdoc/>
		public override long Seek(long offset, SeekOrigin origin)
		{
			ThrowIfDisposed();

			long target;

			switch (origin)
			{
				case SeekOrigin.Begin: target = offset; break;
				case SeekOrigin.Current: target = _position + offset; break;
				case SeekOrigin.End: target = _length + offset; break;
				default: throw new ArgumentOutOfRangeException(nameof(origin));
			}

			if (target < 0)
				throw new IOException("Seek before the beginning of the remote resource.");

			_position = target;

			return _position;
		}

		/// <inheritdoc/>
		public override void Flush()
		{
		}

		/// <inheritdoc/>
		public override void SetLength(long value)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public override void Write(byte[] buffer, int offset, int count)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		protected override void Dispose(bool disposing)
		{
			_disposed = true;
			base.Dispose(disposing);
		}

		private void ThrowIfDisposed()
		{
			if (_disposed)
				throw new ObjectDisposedException(nameof(RemoteRangedStream));
		}
	}
}
