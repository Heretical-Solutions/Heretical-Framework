using System;
using System.IO;

using HereticalSolutions.AssetPipeline.Archives;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Deterministic fixture helpers re-hosted from the pinned family test
	/// helper: the members the remote fixtures consume (deterministic
	/// bytes/guids and archive baking). The remaining source-helper members
	/// (temp-file baking, byte flipping, the counting read stream) are not
	/// consumed by the remote fixtures and are not re-hosted.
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
	}
}