using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// AP3 importer for the sample's FBX-ASCII sources (spec `03_` §2: the
	/// byte-oriented contract). Claims <c>.fbx</c> via extension dispatch,
	/// accepts the header by <see cref="Probe"/> over the first 64 bytes
	/// (FBX-ASCII marker, binary FBX rejected), and parses the stream into an
	/// imported document with one <see cref="MeshDto"/> node (vertex colors
	/// included) plus one <see cref="MaterialDto"/> node referencing the
	/// sample's vertex-color shader.
	///
	/// <para>The mesh node depends on the material node by name (name-based
	/// intra-document dependency), so the baked manifest links every mesh
	/// product to its vertex-color material product.</para>
	/// </summary>
	public sealed class MonorailFbxAsciiImporter : IAssetImporter
	{
		/// <summary>Shader name written into the generated material DTO.</summary>
		public const string VertexColorShaderName = "Heretical/Samples/VertexColorUnlit";

		private static readonly string[] Extensions = { ".fbx" };

		/// <inheritdoc/>
		public IReadOnlyList<string> HandledExtensions
		{
			get { return Extensions; }
		}

		/// <inheritdoc/>
		public EImporterCapability Capabilities
		{
			get { return EImporterCapability.Mesh | EImporterCapability.Material; }
		}

		/// <summary>
		/// Header sniff over the first bytes of the source stream (registry
		/// supplies 64 bytes): FBX-ASCII marker present, binary FBX rejected.
		/// </summary>
		public bool Probe(ReadOnlySpan<byte> header)
		{
			return FbxAsciiReader.ProbeHeader(header);
		}

		/// <inheritdoc/>
		public IImportedDocument Import(ImportSource source, IImportContext context)
		{
			if (source == null)
				throw new ArgumentNullException(nameof(source));

			byte[] bytes = ReadAll(source.Stream);

			string text;

			try
			{
				text = new UTF8Encoding(false, true).GetString(bytes);
			}
			catch (DecoderFallbackException exception)
			{
				throw new AssetImporterException(
					"FBX-ASCII source '" + source.VirtualPath + "' is not valid UTF-8.",
					exception);
			}

			FbxAsciiModel model;

			try
			{
				model = FbxAsciiReader.Parse(text);
			}
			catch (FormatException exception)
			{
				throw new AssetImporterException(
					"FBX-ASCII source '" + source.VirtualPath + "' could not be parsed: "
					+ exception.Message,
					exception);
			}

			string meshName = string.IsNullOrEmpty(model.ModelName)
				? BaseName(source.VirtualPath)
				: model.ModelName;

			string materialName = meshName + "_material";

			var material = new MaterialDto(
				materialName,
				new[]
				{
					MaterialPropertyDto.CreateText("shader", VertexColorShaderName),
				},
				new TextureSlotDto[0]);

			var mesh = new MeshDto(
				meshName,
				materialName,
				model.Vertices,
				null,
				null,
				model.Colors,
				model.Indices,
				null);

			var nodes = new[]
			{
				new ImportedNode(
					meshName,
					EDtoKind.Mesh,
					mesh,
					DtoBinarySerializer.Serialize(mesh),
					new[] { materialName }),
				new ImportedNode(
					materialName,
					EDtoKind.Material,
					material,
					DtoBinarySerializer.Serialize(material),
					null),
			};

			return new ImportedDocument(
				source.VirtualPath,
				source.Extension,
				source.Guid,
				Capabilities,
				nodes);
		}

		private static byte[] ReadAll(Stream stream)
		{
			if (stream is MemoryStream memoryStream
				&& stream.CanSeek
				&& memoryStream.Position == 0)
			{
				return memoryStream.ToArray();
			}

			using (var copy = new MemoryStream())
			{
				stream.CopyTo(copy);

				return copy.ToArray();
			}
		}

		private static string BaseName(string virtualPath)
		{
			if (string.IsNullOrEmpty(virtualPath))
				return string.Empty;

			int slash = virtualPath.LastIndexOf('/');

			string file = slash >= 0 ? virtualPath.Substring(slash + 1) : virtualPath;

			int dot = file.LastIndexOf('.');

			return dot > 0 ? file.Substring(0, dot) : file;
		}
	}
}
