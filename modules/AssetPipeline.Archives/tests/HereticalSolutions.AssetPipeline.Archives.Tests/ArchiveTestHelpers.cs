using System;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Archives;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// Shared helpers for the archive test suite.
	/// </summary>
	public static class ArchiveTestHelpers
	{
		/// <summary>Fixed creation timestamp used by deterministic tests.</summary>
		public const long FixedCreatedUtcTicks = 637000000000000000L;

		/// <summary>
		/// Deterministic pseudo-random bytes (xorshift; no System.Random state).
		/// </summary>
		public static byte[] DeterministicBytes(int length, ulong seed)
		{
			byte[] data = new byte[length];

			ulong state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;

			for (int i = 0; i < length; i++)
			{
				state ^= state << 13;
				state ^= state >> 7;
				state ^= state << 17;

				data[i] = (byte)(state >> 56);
			}

			return data;
		}

		/// <summary>
		/// Highly compressible deterministic bytes (repeating pattern).
		/// </summary>
		public static byte[] CompressibleBytes(int length, byte pattern)
		{
			byte[] data = new byte[length];

			for (int i = 0; i < length; i++)
				data[i] = (byte)(pattern + (i & 0x0F));

			return data;
		}

		/// <summary>
		/// Deterministic guid from a small integer (no Guid.NewGuid in tests).
		/// </summary>
		public static Guid DeterministicGuid(int id)
		{
			byte[] bytes = new byte[16];

			bytes[0] = (byte)(id & 0xFF);
			bytes[1] = (byte)((id >> 8) & 0xFF);
			bytes[2] = (byte)((id >> 16) & 0xFF);
			bytes[3] = (byte)((id >> 24) & 0xFF);
			bytes[15] = 0xA3;

			return new Guid(bytes);
		}

		/// <summary>
		/// Writes an archive to a byte array with the fixed timestamp.
		/// </summary>
		public static byte[] BakeToBytes(Action<IArchiveWriter> populate, long createdUtcTicks = FixedCreatedUtcTicks)
		{
			ArchiveWriter writer = new ArchiveWriter();

			populate(writer);

			using (MemoryStream destination = new MemoryStream())
			{
				writer.Finalize(destination, "test-archive", createdUtcTicks);

				return destination.ToArray();
			}
		}

		/// <summary>
		/// Writes an archive to a temp file and returns its path.
		/// </summary>
		public static string BakeToTempFile(Action<IArchiveWriter> populate, long createdUtcTicks = FixedCreatedUtcTicks)
		{
			string path = Path.Combine(
				Path.GetTempPath(),
				"ap3-test-" + Guid.NewGuid().ToString("N") + ".ap3a");

			byte[] bytes = BakeToBytes(populate, createdUtcTicks);

			File.WriteAllBytes(path, bytes);

			return path;
		}

		/// <summary>
		/// Flips one byte at an absolute file offset.
		/// </summary>
		public static void FlipByte(string path, long offset)
		{
			using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
			{
				stream.Seek(offset, SeekOrigin.Begin);

				int value = stream.ReadByte();

				stream.Seek(offset, SeekOrigin.Begin);
				stream.WriteByte((byte)(value ^ 0xFF));
			}
		}

		/// <summary>
		/// Read-through stream wrapper counting the bytes physically pulled from
		/// the underlying stream (used to prove lazy reads).
		/// </summary>
		public sealed class CountingReadStream : Stream
		{
			private readonly Stream _inner;

			public CountingReadStream(Stream inner)
			{
				_inner = inner;
			}

			public long BytesRead { get; private set; }

			public override bool CanRead => _inner.CanRead;
			public override bool CanSeek => _inner.CanSeek;
			public override bool CanWrite => false;
			public override long Length => _inner.Length;

			public override long Position
			{
				get => _inner.Position;
				set => _inner.Position = value;
			}

			public override int Read(byte[] buffer, int offset, int count)
			{
				int read = _inner.Read(buffer, offset, count);

				BytesRead += read;

				return read;
			}

			public override long Seek(long offset, SeekOrigin origin) => _inner.Seek(offset, origin);
			public override void Flush() { }
			public override void SetLength(long value) => throw new NotSupportedException();
			public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

			protected override void Dispose(bool disposing)
			{
				if (disposing)
					_inner.Dispose();

				base.Dispose(disposing);
			}
		}
	}
}
