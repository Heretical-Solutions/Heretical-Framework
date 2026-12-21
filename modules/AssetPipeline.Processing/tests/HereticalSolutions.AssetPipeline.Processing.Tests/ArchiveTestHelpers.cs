using System;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Deterministic fixture helpers re-hosted from the pinned family test
	/// helper (AssetPipelineV3.Tests/ArchiveTestHelpers.cs): the members the
	/// processing fixtures consume (implementations unchanged, BCL-only). The
	/// archive-baking members of the source helper (FixedCreatedUtcTicks,
	/// BakeToBytes/BakeToTempFile/FlipByte/CountingReadStream/CompressibleBytes)
	/// belong to the archive family's own test suite and are not re-hosted here
	/// (see the module dossier).
	/// </summary>
	public static class ArchiveTestHelpers
	{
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
	}
}
