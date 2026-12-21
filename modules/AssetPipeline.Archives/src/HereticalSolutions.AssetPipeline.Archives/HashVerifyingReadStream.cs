using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Read-only stream decorator that verifies an xxHash64 checksum over the raw
	/// bytes as they are consumed. When the expected end of the stream is reached,
	/// the accumulated hash is compared against the expected value and a mismatch
	/// surfaces as an <see cref="ArchiveChecksumException"/> — never silent
	/// wrong-bytes. Note: trailing bytes past the expected
	/// length are not checked; producers guarantee exact lengths.
	/// </summary>
	public sealed class HashVerifyingReadStream : Stream
	{
		private readonly Stream _inner;
		private readonly ulong _expectedHash;
		private readonly string _subject;
		private readonly bool _leaveOpen;

		private XxHash64 _hasher;
		private bool _verified;

		/// <summary>
		/// Creates the verifying stream.
		/// </summary>
		/// <param name="inner">Stream over exactly the raw content (Length == raw length).</param>
		/// <param name="expectedHash">xxHash64 expected over the full content.</param>
		/// <param name="subject">Human-readable subject for error messages.</param>
		/// <param name="leaveOpen">When true, disposing this stream leaves <paramref name="inner"/> open.</param>
		public HashVerifyingReadStream(Stream inner, ulong expectedHash, string subject, bool leaveOpen = false)
		{
			_inner = inner;
			_expectedHash = expectedHash;
			_subject = subject;
			_leaveOpen = leaveOpen;
			_hasher = XxHash64.Create();
		}

		/// <inheritdoc/>
		public override bool CanRead
		{
			get { return _inner.CanRead; }
		}

		/// <inheritdoc/>
		public override bool CanSeek
		{
			get { return _inner.CanSeek; }
		}

		/// <inheritdoc/>
		public override bool CanWrite
		{
			get { return false; }
		}

		/// <inheritdoc/>
		public override long Length
		{
			get { return _inner.Length; }
		}

		/// <inheritdoc/>
		public override long Position
		{
			get { return _inner.Position; }
			set { Seek(value, SeekOrigin.Begin); }
		}

		/// <inheritdoc/>
		public override int Read(byte[] buffer, int offset, int count)
		{
			int read = _inner.Read(buffer, offset, count);

			if (read > 0)
			{
				_hasher.Update(buffer, offset, read);
			}
			else if (!_verified && _inner.Position >= _inner.Length)
			{
				Verify();
			}

			return read;
		}

		/// <inheritdoc/>
		public override long Seek(long offset, SeekOrigin origin)
		{
			long position = _inner.Seek(offset, origin);

			// Seeks other than a rewind break the contiguous byte stream the
			// running hash is computed over; reset and re-hash on the next read.
			_hasher = XxHash64.Create();
			_verified = false;

			return position;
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

		private void Verify()
		{
			ulong actual = _hasher.FinalizeHash();

			_verified = true;

			if (actual != _expectedHash)
				throw new ArchiveChecksumException(_subject, _expectedHash, actual);
		}
	}
}
