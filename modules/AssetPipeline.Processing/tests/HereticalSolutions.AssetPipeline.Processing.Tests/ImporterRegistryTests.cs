using System;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Importer registry tests: byte-oriented import contract (memory streams,
	/// never paths), extension dispatch, magic-byte probe, the Raw fallback
	/// slot, and loud failures.
	/// </summary>
	[TestFixture]
	public class ImporterRegistryTests
	{
		private AssetImporterRegistry registry;

		[SetUp]
		public void SetUp()
		{
			registry = new AssetImporterRegistry();
		}

		private static ImportSource Source(string virtualPath, byte[] bytes)
		{
			return new ImportSource(
				virtualPath,
				new MemoryStream(bytes, false),
				ArchiveTestHelpers.DeterministicGuid(500));
		}

		[Test]
		public void RawImporter_PassesBytesThrough_Unchanged()
		{
			var raw = new RawImporter();

			byte[] payload = ArchiveTestHelpers.DeterministicBytes(1000, 99);

			IImportedDocument document = raw.Import(Source("blob.dat", payload), null);

			Assert.AreEqual(EImporterCapability.Raw, document.Capabilities);
			Assert.AreEqual(1, document.Nodes.Count);
			Assert.AreEqual("blob", document.Nodes[0].Name);
			Assert.AreEqual(EDtoKind.Raw, document.Nodes[0].Kind);
			Assert.IsNull(document.Nodes[0].Dto);
			Assert.AreEqual(payload.Length, document.Nodes[0].Data.Length);
			Assert.AreEqual(payload[123], document.Nodes[0].Data[123]);
		}

		[Test]
		public void TextImporter_DecodesUtf8_AndRejectsBinaryProbe()
		{
			var text = new TextImporter();

			Assert.IsTrue(text.Probe(Encoding.UTF8.GetBytes("hello world\n")));
			Assert.IsFalse(text.Probe(new byte[] { 0x00, 0x01, 0x02 }));

			IImportedDocument document = text.Import(
				Source("notes.txt", Encoding.UTF8.GetBytes("line one\nline two\n")),
				null);

			Assert.AreEqual(1, document.Nodes.Count);

			string roundTripped = Encoding.UTF8.GetString(document.Nodes[0].Data);

			Assert.AreEqual("line one\nline two\n", roundTripped);
		}

		[Test]
		public void PpmImporter_DecodesP6_RoundTripsRaster()
		{
			var ppm = new PpmImporter();

			Assert.IsTrue(ppm.Probe(Encoding.ASCII.GetBytes("P6\n")));
			Assert.IsFalse(ppm.Probe(Encoding.ASCII.GetBytes("P3\n")));

			// 2x1 RGB, with a comment line in the header.
			var builder = new MemoryStream();

			byte[] header = Encoding.ASCII.GetBytes("P6\n# a comment\n2 1\n255\n");

			builder.Write(header, 0, header.Length);

			byte[] raster = { 255, 0, 0, 0, 255, 0 };

			builder.Write(raster, 0, raster.Length);

			IImportedDocument document = ppm.Import(
				Source("tex.ppm", builder.ToArray()),
				null);

			Assert.AreEqual(EImporterCapability.Texture, document.Capabilities);

			var dto = document.Nodes[0].Dto as TextureDto;

			Assert.IsNotNull(dto);
			Assert.AreEqual(2, dto.Width);
			Assert.AreEqual(1, dto.Height);
			Assert.AreEqual(3, dto.Channels);
			Assert.AreEqual(TextureDto.UncompressedCodecId, dto.Codec);
			Assert.AreEqual(6, dto.Pixels.Length);
			Assert.AreEqual(255, dto.Pixels[0]);
			Assert.AreEqual(255, dto.Pixels[4]);

			// The serialized payload round-trips through the DTO serializer.
			var reparsed = DtoBinarySerializer.Deserialize(document.Nodes[0].Data) as TextureDto;

			Assert.IsNotNull(reparsed);
			Assert.AreEqual(2, reparsed.Width);
		}

		[Test]
		public void PpmImporter_TruncatedRaster_Throws()
		{
			var ppm = new PpmImporter();

			byte[] truncated = Encoding.ASCII.GetBytes("P6\n4 4\n255\n" + "abc");

			Assert.Throws<AssetImporterException>(
				() => ppm.Import(Source("bad.ppm", truncated), null));
		}

		[Test]
		public void Registry_ExtensionDispatch_RoutesByExtension()
		{
			registry.Register(new TextImporter());

			registry.FallbackImporter = new RawImporter();

			byte[] text = Encoding.UTF8.GetBytes("plain text");

			IImportedDocument document = registry.Import(Source("file.txt", text), null);

			// Text importer normalizes through its text decode (identical for
			// clean UTF-8 input).
			Assert.AreEqual(text.Length, document.Nodes[0].Data.Length);
		}

		[Test]
		public void Registry_UnknownExtension_FallsToRawFallback()
		{
			registry.FallbackImporter = new RawImporter();

			byte[] binary = ArchiveTestHelpers.DeterministicBytes(64, 5);

			IImportedDocument document = registry.Import(Source("model.fbx", binary), null);

			Assert.AreEqual(EImporterCapability.Raw, document.Capabilities);
			Assert.AreEqual(EDtoKind.Raw, document.Nodes[0].Kind);
		}

		[Test]
		public void Registry_ProbeRejectsMismatchedContent_Loudly()
		{
			// A .ppm file whose content is NOT P6: the probe rejects it and the
			// registry fails loudly instead of silently decoding garbage.
			registry.Register(new PpmImporter());

			IAssetImporter importer;
			string failure;

			bool resolved = registry.TryResolve(
				Source("fake.ppm", Encoding.ASCII.GetBytes("not a ppm file at all")),
				out importer,
				out failure);

			Assert.IsFalse(resolved);
			Assert.IsNotNull(failure);

			Assert.Throws<AssetImporterException>(
				() => registry.Import(Source("fake.ppm", Encoding.ASCII.GetBytes("binary\x01\x02")), null));
		}

		[Test]
		public void Registry_DuplicateExtensionRegistration_Throws()
		{
			registry.Register(new TextImporter());

			Assert.Throws<ArgumentException>(() => registry.Register(new TextImporter()));

			// Same instance re-registering is also rejected.
			var ppm = new PpmImporter();

			registry.Register(ppm);

			Assert.Throws<ArgumentException>(() => registry.Register(ppm));
		}

		[Test]
		public void Registry_ImportSourceStream_IsReadNotTheFilesystem()
		{
			// The byte-oriented contract: import works on a memory stream whose
			// "virtual path" names a file that does not exist on disk.
			registry.FallbackImporter = new RawImporter();

			byte[] bytes = { 1, 2, 3 };

			IImportedDocument document = registry.Import(
				Source("/nonexistent/virtual/path/blob.dat", bytes),
				null);

			Assert.AreEqual(3, document.Nodes[0].Data.Length);
		}
	}
}
