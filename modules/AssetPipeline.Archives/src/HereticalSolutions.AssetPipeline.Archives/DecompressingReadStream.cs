using System;
using System.IO;

namespace HereticalSolutions.AssetPipeline.Archives
{
	/// <summary>
	/// Sequential read stream that inflates a chunked-compressed stored payload
	/// block by block — one file read inflates only its blocks.
	/// The block table ([Int32 stored length] per block) is read up front; block
	/// bytes are read and decompressed on demand as the consumer advances.
	/// Supports absolute seeking within the entry (re-inflating intermediate
	/// blocks as needed). Reads are forward-optimized: sequential consumption never
	/// re-reads a block.
	/// </summary>
	public sealed class DecompressingReadStream : Stream
	{
		private readonly Stream _inner;
		private readonly long _origin;
		private readonly int[] _blockStoredLengths;
		private readonly long[] _blockOffsets;
		private readonly int _blockSize;
		private readonly long _rawLength;
		private readonly IArchiveCodec _codec;
		private readonly bool _leaveOpen;

		private byte[] _readBuffer;
		private byte[] _inflatedBlock;
		private int _inflatedBlockIndex = -1;
		private int _inflatedLength;

		private long _position;

		/// <summary>
		/// Creates the decompressing stream.
		/// </summary>
		/// <param name="inner">The (seekable) archive stream.</param>
		/// <param name="origin">Absolute offset of the stored payload region.</param>
		/// <param name="rawLength">Raw (uncompressed) payload length.</param>
		/// <param name="blockSize">Raw bytes per block (header block size).</param>
		/// <param name="codec">Codec to inflate blocks with.</param>
		/// <param name="leaveOpen">When true, disposing leaves <paramref name="inner"/> open.</param>
		public DecompressingReadStream(
			Stream inner,
			long origin,
			long rawLength,
			int blockSize,
			IArchiveCodec codec,
			bool leaveOpen = false)
		{
			if (!inner.CanSeek)
				throw new ArgumentException("Underlying stream must be seekable.", nameof(inner));

			_inner = inner;
			_origin = origin;
			_rawLength = rawLength;
			_blockSize = blockSize;
			_codec = codec;
			_leaveOpen = leaveOpen;

			int blockCount = rawLength == 0
				? 0
				: (int)((rawLength + blockSize - 1) / blockSize);

			_blockStoredLengths = new int[blockCount];
			_blockOffsets = new long[blockCount];

			// Read the block table only (4 bytes per block) — block bytes stay lazy.
			_inner.Seek(_origin, SeekOrigin.Begin);

			BinaryReader reader = new BinaryReader(_inner, System.Text.Encoding.UTF8, true);

			long offset = _origin + (long)blockCount * 4;

			for (int i = 0; i < blockCount; i++)
			{
				int storedLength = reader.ReadInt32();

				if (storedLength < 0 || storedLength > blockSize * 2L + 64)
				{
					throw new ArchiveFormatException(string.Format(
						"Invalid stored block length {0} at block {1}.",
						storedLength,
						i));
				}

				_blockStoredLengths[i] = storedLength;
				_blockOffsets[i] = offset;

				offset += storedLength;
			}

			_readBuffer = new byte[blockSize];
			_inflatedBlock = new byte[blockSize];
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
			get { return _rawLength; }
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
			int totalRead = 0;

			while (count > 0 && _position < _rawLength)
			{
				int blockIndex = (int)(_position / _blockSize);
				int blockOffset = (int)(_position % _blockSize);

				EnsureBlockInflated(blockIndex);

				int available = _inflatedLength - blockOffset;
				int step = Math.Min(count, available);

				Buffer.BlockCopy(_inflatedBlock, blockOffset, buffer, offset, step);

				offset += step;
				count -= step;
				totalRead += step;
				_position += step;
			}

			return totalRead;
		}

		/// <inheritdoc/>
		public override long Seek(long offset, SeekOrigin origin)
		{
			long target;

			switch (origin)
			{
				case SeekOrigin.Begin: target = offset; break;
				case SeekOrigin.Current: target = _position + offset; break;
				case SeekOrigin.End: target = _rawLength + offset; break;
				default: throw new ArgumentOutOfRangeException(nameof(origin));
			}

			if (target < 0)
				throw new IOException("Attempted to seek before the start of the payload window.");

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

		private void EnsureBlockInflated(int blockIndex)
		{
			if (_inflatedBlockIndex == blockIndex)
				return;

			int storedLength = _blockStoredLengths[blockIndex];

			if (_readBuffer.Length < storedLength)
				_readBuffer = new byte[storedLength];

			_inner.Seek(_blockOffsets[blockIndex], SeekOrigin.Begin);

			int read = 0;

			while (read < storedLength)
			{
				int chunk = _inner.Read(_readBuffer, read, storedLength - read);

				if (chunk <= 0)
				{
					throw new ArchiveFormatException(string.Format(
						"Truncated stored payload at block {0} ({1} of {2} bytes read).",
						blockIndex,
						read,
						storedLength));
				}

				read += chunk;
			}

			long rawBlockStart = (long)blockIndex * _blockSize;
			int expectedLength = (int)Math.Min(_blockSize, _rawLength - rawBlockStart);

			_codec.Decompress(_readBuffer, 0, storedLength, _inflatedBlock, expectedLength);

			_inflatedBlockIndex = blockIndex;
			_inflatedLength = expectedLength;
		}
	}
}
