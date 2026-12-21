using System;

using HereticalSolutions.AssetPipeline.Archives;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// Codec-surface tests: the zero-dependency pass-through NoneCodec and the
	/// codec registry. The LZ4 codec compiles unconditionally (the former
	/// LZ4_SUPPORT gate was removed 2026-12-17), so the registry's unregistered-id
	/// rejection is asserted against a manually built None-only registry and is
	/// build-independent.
	/// </summary>
	[TestFixture]
	public class ArchiveCodecTests
	{
		[Test]
		public void NoneCodec_Id_IsNone()
		{
			Assert.AreEqual(ArchiveCodecId.None, NoneCodec.Instance.Id);
		}

		[Test]
		public void NoneCodec_Compress_CopiesSourceRange()
		{
			byte[] source = ArchiveTestHelpers.DeterministicBytes(64, 999);
			byte[] destination = new byte[64];

			int written = NoneCodec.Instance.Compress(source, 8, 32, destination);

			Assert.AreEqual(32, written);

			for (int i = 0; i < 32; i++)
				Assert.AreEqual(source[8 + i], destination[i], "Compressed byte " + i);
		}

		[Test]
		public void NoneCodec_Decompress_RoundTrip()
		{
			byte[] original = ArchiveTestHelpers.DeterministicBytes(256, 123);
			byte[] compressed = new byte[256];
			byte[] decompressed = new byte[256];

			int written = NoneCodec.Instance.Compress(original, 0, original.Length, compressed);
			int read = NoneCodec.Instance.Decompress(compressed, 0, written, decompressed, written);

			Assert.AreEqual(original.Length, read);
			CollectionAssert.AreEqual(original, decompressed);
		}

		[Test]
		public void NoneCodec_Decompress_SizeMismatch_Throws()
		{
			byte[] data = new byte[16];

			Assert.Throws<ArchiveFormatException>(() =>
			{
				NoneCodec.Instance.Decompress(data, 0, 16, new byte[16], 8);
			});
		}

		[Test]
		public void Registry_RegisterAndResolve_ReturnsSameInstance()
		{
			ArchiveCodecRegistry registry = new ArchiveCodecRegistry();

			registry.Register(NoneCodec.Instance);

			Assert.AreSame(NoneCodec.Instance, registry.Resolve(ArchiveCodecId.None));
		}

		[Test]
		public void Registry_Resolve_UnregisteredId_Throws()
		{
			// A manually built registry with only None registered rejects the Lz4 id
			// (Lz4Codec was never registered here), so this assertion is
			// build-independent.
			ArchiveCodecRegistry registry = new ArchiveCodecRegistry();

			registry.Register(NoneCodec.Instance);

			Assert.Throws<ArchiveFormatException>(() => registry.Resolve(ArchiveCodecId.Lz4));
		}

		[Test]
		public void Registry_CreateDefault_ResolvesNone()
		{
			ArchiveCodecRegistry registry = ArchiveCodecRegistry.CreateDefault();

			Assert.AreSame(NoneCodec.Instance, registry.Resolve(ArchiveCodecId.None));
		}
	}
}