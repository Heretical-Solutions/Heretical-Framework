using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Real pass-through importer (Raw capability): the source bytes are the
	/// product. Serves as the registry's fallback slot: unknown formats (e.g.
	/// particle-effect .efk files) fall to Raw instead of a stubbed decode;
	/// silence is forbidden.
	/// </summary>
	public sealed class RawImporter : IAssetImporter
	{
		private static readonly string[] NoExtensions = new string[0];

		/// <inheritdoc/>
		public IReadOnlyList<string> HandledExtensions
		{
			get { return NoExtensions; }
		}

		/// <inheritdoc/>
		public EImporterCapability Capabilities
		{
			get { return EImporterCapability.Raw; }
		}

		/// <summary>
		/// Raw accepts every header — it never decodes, so there is nothing to
		/// reject. Extension dispatch is what routes sources here.
		/// </summary>
		public bool Probe(ReadOnlySpan<byte> header)
		{
			return true;
		}

		/// <inheritdoc/>
		public IImportedDocument Import(ImportSource source, IImportContext context)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			byte[] bytes = ReadAll(source.Stream);

			string name = BaseName(source.VirtualPath);

			var node = new ImportedNode(
				name,
				EDtoKind.Raw,
				null,
				bytes,
				null);

			return new ImportedDocument(
				source.VirtualPath,
				source.Extension,
				source.Guid,
				EImporterCapability.Raw,
				new[] { node });
		}

		internal static string BaseName(string virtualPath)
		{
			if (string.IsNullOrEmpty(virtualPath))
				return string.Empty;

			int slash = virtualPath.LastIndexOf('/');

			string file = slash >= 0 ? virtualPath.Substring(slash + 1) : virtualPath;

			int dot = file.LastIndexOf('.');

			return dot > 0 ? file.Substring(0, dot) : file;
		}

		internal static byte[] ReadAll(Stream stream)
		{
			if (stream is MemoryStream memoryStream
				&& stream.CanSeek
				&& stream.Position == 0)
			{
				return memoryStream.ToArray();
			}

			using (MemoryStream copy = new MemoryStream())
			{
				stream.CopyTo(copy);

				return copy.ToArray();
			}
		}
	}
}
