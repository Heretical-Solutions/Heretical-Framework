using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Read-only window over a stored (already plain) payload region of the archive
	/// file: seeks are translated into ranged reads on the underlying archive
	/// stream. Only the [DataOffset, DataOffset + StoredLength) span is ever read.
	/// </summary>
	public sealed class RangedReadStream : Stream
	{
		private readonly Stream _inner;
		private readonly long _origin;
		private readonly long _length;
		private readonly bool _leaveOpen;

		private long _position;

		/// <summary>
		/// Creates the window.
		/// </summary>
		/// <param name="inner">The (seekable) archive stream.</param>
		/// <param name="origin">Absolute offset of the payload region.</param>
		/// <param name="length">Length of the payload region in bytes.</param>
		/// <param name="leaveOpen">When true, disposing this window leaves <paramref name="inner"/> open.</param>
		public RangedReadStream(Stream inner, long origin, long length, bool leaveOpen = false)
		{
			if (!inner.CanSeek)
				throw new ArgumentException("Underlying stream must be seekable.", nameof(inner));

			_inner = inner;
			_origin = origin;
			_length = length;
			_leaveOpen = leaveOpen;
			_position = 0;
		}

		/// <inheritdoc/>
		public override bool CanRead
		{
			get { return true; }
		}

		/// <inheritdoc/>
		public override bool CanSeek
		{
			get { return true; }
		}

		/// <inheritdoc/>
		public override bool CanWrite
		{
			get { return false; }
		}

		/// <inheritdoc/>
		public override long Length
		{
			get { return _length; }
		}

		/// <inheritdoc/>
		public override long Position
		{
			get { return _position; }
			set { Seek(value, SeekOrigin.Begin); }
		}

		/// <inheritdoc/>
		public override int Read(byte[] buffer, int offset, int count)
		{
			long remaining = _length - _position;

			if (remaining <= 0)
				return 0;

			if (count > remaining)
				count = (int)remaining;

			_inner.Seek(_origin + _position, SeekOrigin.Begin);

			int read = _inner.Read(buffer, offset, count);

			_position += read;

			return read;
		}

		/// <inheritdoc/>
		public override long Seek(long offset, SeekOrigin origin)
		{
			long target;

			switch (origin)
			{
				case SeekOrigin.Begin: target = offset; break;
				case SeekOrigin.Current: target = _position + offset; break;
				case SeekOrigin.End: target = _length + offset; break;
				default: throw new ArgumentOutOfRangeException(nameof(origin));
			}

			if (target < 0)
				throw new IOException("Attempted to seek before the start of the payload window.");

			// Seeking past the end is legal (reads return 0).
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
			if (disposing && !_leaveOpen)
				_inner.Dispose();

			base.Dispose(disposing);
		}
	}
}
