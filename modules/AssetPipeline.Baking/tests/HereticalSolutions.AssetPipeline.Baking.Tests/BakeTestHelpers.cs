using System;
using System.IO;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Baking.Tests
{
	/// <summary>
	/// Deterministic fixture helpers re-hosted from the pinned family test
	/// helpers (AssetPipelineV3.Tests/ArchiveTestHelpers.cs and
	/// AssetPipelineV3.Tests/RecipeEngineTests.cs): the members the baking
	/// fixtures consume (implementations unchanged, BCL-only). The
	/// archive-construction members of the source helper
	/// (DeterministicBytes, BakeToBytes/BakeToTempFile/FlipByte/
	/// CountingReadStream/CompressibleBytes) belong to the archive family's
	/// own test suite and are not re-hosted here (see the module dossier).
	/// </summary>
	public static class BakeTestHelpers
	{
		/// <summary>Fixed creation timestamp used by deterministic tests.</summary>
		public const long FixedCreatedUtcTicks = 637000000000000000L;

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
		/// Builds a minimal binary PPM (P6) fixture from a raster buffer.
		/// </summary>
		public static byte[] BuildPpm(int width, int height, byte[] raster)
		{
			using (var stream = new MemoryStream())
			{
				byte[] header = Encoding.ASCII.GetBytes(
					"P6\n" + width + " " + height + "\n255\n");

				stream.Write(header, 0, header.Length);
				stream.Write(raster, 0, raster.Length);

				return stream.ToArray();
			}
		}
	}
}