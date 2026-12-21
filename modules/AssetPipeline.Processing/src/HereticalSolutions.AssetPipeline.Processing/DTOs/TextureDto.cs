namespace HereticalSolutions.AssetPipeline.Processing.DTOs
{
	/// <summary>
	/// A texture with pixel data, plus the codec id written by
	/// <c>texture.compress</c> — <c>none</c> for the raw pass-through codec.
	/// </summary>
	public interface ITextureDto : IDto
	{
		/// <summary>Pixel width.</summary>
		int Width { get; }

		/// <summary>Pixel height.</summary>
		int Height { get; }

		/// <summary>Channels per pixel (e.g. 3 = RGB, 4 = RGBA).</summary>
		int Channels { get; }

		/// <summary>
		/// Codec id the pixel payload is stored with (<c>none</c> = raw pixels;
		/// other codecs register behind the codec interface).
		/// </summary>
		string Codec { get; }

		/// <summary>Pixel (or codec-transformed) payload.</summary>
		byte[] Pixels { get; }
	}

	/// <summary>
	/// Immutable texture DTO. Serialized schema v1.
	/// </summary>
	public sealed class TextureDto : ITextureDto
	{
		/// <summary>Current schema version.</summary>
		public const int CurrentSchemaVersion = 1;

		/// <summary>Codec id of uncompressed pixel data (mirrors <c>texture.compress</c>'s None codec).</summary>
		public const string UncompressedCodecId = "none";

		/// <summary>Creates the DTO; the pixel array is cloned.</summary>
		public TextureDto(
			string name,
			int width,
			int height,
			int channels,
			string codec,
			byte[] pixels)
			: this(CurrentSchemaVersion, name, width, height, channels, codec, pixels)
		{
		}

		internal TextureDto(
			int schemaVersion,
			string name,
			int width,
			int height,
			int channels,
			string codec,
			byte[] pixels)
		{
			SchemaVersion = schemaVersion;
			Name = name ?? string.Empty;
			Width = width;
			Height = height;
			Channels = channels;
			Codec = codec ?? UncompressedCodecId;
			Pixels = pixels != null ? (byte[])pixels.Clone() : new byte[0];
		}

		/// <inheritdoc/>
		public int SchemaVersion { get; }

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public EDtoKind Kind
		{
			get { return EDtoKind.Texture; }
		}

		/// <inheritdoc/>
		public int Width { get; }

		/// <inheritdoc/>
		public int Height { get; }

		/// <inheritdoc/>
		public int Channels { get; }

		/// <inheritdoc/>
		public string Codec { get; }

		/// <inheritdoc/>
		public byte[] Pixels { get; }

		/// <inheritdoc/>
		public string[] DependencyNames
		{
			get { return EmptyDependencies; }
		}

		private static readonly string[] EmptyDependencies = new string[0];
	}
}
