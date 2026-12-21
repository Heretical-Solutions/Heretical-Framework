using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Real text importer: decodes the source as text (UTF-8 with a permissive
	/// fallback for high bytes) and emits one Raw node whose payload is the
	/// UTF-8 encoding of the decoded text. The probe rejects headers containing
	/// NUL or control bytes — binary payloads must not be silently treated as
	/// text.
	/// </summary>
	public sealed class TextImporter : IAssetImporter
	{
		private static readonly string[] Extensions = { ".txt", ".md", ".csv", ".json", ".xml" };

		/// <inheritdoc/>
		public IReadOnlyList<string> HandledExtensions
		{
			get { return Extensions; }
		}

		/// <inheritdoc/>
		public EImporterCapability Capabilities
		{
			get { return EImporterCapability.Raw; }
		}

		/// <summary>
		/// Text sniff: reject NUL bytes and non-whitespace control bytes — a
		/// header with those is not a text file.
		/// </summary>
		public bool Probe(ReadOnlySpan<byte> header)
		{
			for (int i = 0; i < header.Length; i++)
			{
				byte value = header[i];

				if (value == 0)
					return false;

				if (value < 0x20
					&& value != (byte)'\t'
					&& value != (byte)'\n'
					&& value != (byte)'\r')
				{
					return false;
				}
			}

			return true;
		}

		/// <inheritdoc/>
		public IImportedDocument Import(ImportSource source, IImportContext context)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			byte[] bytes = RawImporter.ReadAll(source.Stream);

			string text;

			try
			{
				// Strict UTF-8 first; a permissive single-byte fallback keeps
				// legacy Latin-1 sources importable without corrupting real text.
				text = new UTF8Encoding(false, true).GetString(bytes);
			}
			catch (DecoderFallbackException)
			{
				// Manual Latin-1 mapping (byte value = code point) — no
				// Encoding.GetEncoding code-page provider dependency, which is
				// not guaranteed on every .NET profile.
				char[] chars = new char[bytes.Length];

				for (int i = 0; i < bytes.Length; i++)
					chars[i] = (char)bytes[i];

				text = new string(chars);
			}

			byte[] payload = new UTF8Encoding(false).GetBytes(text);

			string name = RawImporter.BaseName(source.VirtualPath);

			var node = new ImportedNode(
				name,
				EDtoKind.Raw,
				null,
				payload,
				null);

			return new ImportedDocument(
				source.VirtualPath,
				source.Extension,
				source.Guid,
				EImporterCapability.Raw,
				new[] { node });
		}
	}
}
