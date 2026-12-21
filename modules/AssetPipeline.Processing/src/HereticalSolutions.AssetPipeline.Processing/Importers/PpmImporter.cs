using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Real image importer for binary PPM (P6, maxval ≤ 255): decodes the header
	/// (whitespace- and comment-tolerant per the Netpbm spec) and emits one
	/// Texture node with the raw RGB raster as its pixel payload. The format is
	/// byte-oriented, probeable by a two-byte magic, and lossless — no external
	/// image library required.
	/// </summary>
	public sealed class PpmImporter : IAssetImporter
	{
		private static readonly string[] Extensions = { ".ppm" };

		/// <inheritdoc/>
		public IReadOnlyList<string> HandledExtensions
		{
			get { return Extensions; }
		}

		/// <inheritdoc/>
		public EImporterCapability Capabilities
		{
			get { return EImporterCapability.Texture; }
		}

		/// <summary>Magic-byte sniff: "P6".</summary>
		public bool Probe(ReadOnlySpan<byte> header)
		{
			return header.Length >= 2
				&& header[0] == (byte)'P'
				&& header[1] == (byte)'6';
		}

		/// <inheritdoc/>
		public IImportedDocument Import(ImportSource source, IImportContext context)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			byte[] bytes = RawImporter.ReadAll(source.Stream);

			int cursor = 0;

			// Magic.
			if (bytes.Length < 2 || bytes[0] != (byte)'P' || bytes[1] != (byte)'6')
			{
				throw new AssetImporterException(
					"PPM importer: '" + source.VirtualPath + "' does not start with the P6 magic.");
			}

			cursor = 2;

			int width = ReadTokenInt(bytes, ref cursor, source.VirtualPath, "width");
			int height = ReadTokenInt(bytes, ref cursor, source.VirtualPath, "height");
			int maxValue = ReadTokenInt(bytes, ref cursor, source.VirtualPath, "maxval");

			if (width <= 0 || height <= 0)
			{
				throw new AssetImporterException(
					"PPM importer: '" + source.VirtualPath + "' has a non-positive extent ("
					+ width + "x" + height + ").");
			}

			if (maxValue <= 0 || maxValue > 255)
			{
				throw new AssetImporterException(
					"PPM importer: '" + source.VirtualPath + "' maxval " + maxValue
					+ " is unsupported (only maxval ≤ 255 / single-byte samples).");
			}

			// Exactly one whitespace byte separates the maxval token from the raster.
			if (cursor >= bytes.Length || !IsWhitespace(bytes[cursor]))
			{
				throw new AssetImporterException(
					"PPM importer: '" + source.VirtualPath + "' is missing the raster separator.");
			}

			cursor++;

			long expected = (long)width * height * 3;

			if (bytes.Length - cursor < expected)
			{
				throw new AssetImporterException(
					"PPM importer: '" + source.VirtualPath + "' raster truncated (expected "
					+ expected + " bytes, found " + (bytes.Length - cursor) + ").");
			}

			byte[] pixels = new byte[expected];

			Buffer.BlockCopy(bytes, cursor, pixels, 0, (int)expected);

			string name = RawImporter.BaseName(source.VirtualPath);

			var texture = new TextureDto(
				name,
				width,
				height,
				3,
				TextureDto.UncompressedCodecId,
				pixels);

			byte[] serialized = DtoBinarySerializer.Serialize(texture);

			var node = new ImportedNode(
				name,
				EDtoKind.Texture,
				texture,
				serialized,
				null);

			return new ImportedDocument(
				source.VirtualPath,
				source.Extension,
				source.Guid,
				EImporterCapability.Texture,
				new[] { node });
		}

		private static int ReadTokenInt(
			byte[] bytes,
			ref int cursor,
			string virtualPath,
			string field)
		{
			SkipWhitespaceAndComments(bytes, ref cursor);

			int start = cursor;

			while (cursor < bytes.Length && bytes[cursor] >= (byte)'0' && bytes[cursor] <= (byte)'9')
				cursor++;

			if (cursor == start)
			{
				throw new AssetImporterException(
					"PPM importer: '" + virtualPath + "' has no " + field + " token.");
			}

			int value = 0;

			for (int i = start; i < cursor; i++)
				value = value * 10 + (bytes[i] - (byte)'0');

			return value;
		}

		private static void SkipWhitespaceAndComments(byte[] bytes, ref int cursor)
		{
			while (cursor < bytes.Length)
			{
				if (IsWhitespace(bytes[cursor]))
				{
					cursor++;

					continue;
				}

				// '#' starts a comment that runs to the end of the line.
				if (bytes[cursor] == (byte)'#')
				{
					while (cursor < bytes.Length && bytes[cursor] != (byte)'\n')
						cursor++;

					continue;
				}

				return;
			}
		}

		private static bool IsWhitespace(byte value)
		{
			return value == (byte)' '
				|| value == (byte)'\t'
				|| value == (byte)'\r'
				|| value == (byte)'\n';
		}
	}
}
