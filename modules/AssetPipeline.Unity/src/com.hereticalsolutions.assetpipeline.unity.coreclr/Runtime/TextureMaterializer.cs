using UnityEngine;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// Materializes <see cref="TextureDto"/> payloads into <see cref="Texture2D"/>
	/// instances (spec §4.4).
	///
	/// <para>Two payload shapes are supported:</para>
	/// <list type="bullet">
	/// <item><description><c>codec == "none"</c>: raw pixel bytes, loaded via
	/// <see cref="Texture2D.LoadRawTextureData(byte[])"/> — the format is derived
	/// from the channel count (1 → R8, 3 → RGB24, 4 → RGBA32).</description></item>
	/// <item><description>any other codec id: the payload is treated as an encoded
	/// image stream (PNG/JPEG/TGA/EXR…) and decoded through
	/// <see cref="ImageConversion.LoadImage(Texture2D, byte[])"/> — the bake side
	/// keeps the source bytes verbatim for codecs the engine understands.</description></item>
	/// </list>
	///
	/// <para>Failures are loud (<see cref="AssetRuntimeException"/>): a texture
	/// that cannot be decoded must fail the acquire, never silently produce a
	/// half-loaded texture.</para>
	/// </summary>
	public sealed class TextureMaterializer : IAssetMaterializer<ITextureDto, Texture2D>
	{
		/// <inheritdoc/>
		public string TypeTag
		{
			get { return DtoBinarySerializer.TypeTagFor(EDtoKind.Texture); }
		}

		/// <inheritdoc/>
		public Texture2D Materialize(ITextureDto dto, IMaterializeContext context)
		{
			if (dto == null)
				throw new System.ArgumentNullException(nameof(dto));

			if (dto.Pixels == null || dto.Pixels.Length == 0)
			{
				throw new AssetRuntimeException(
					"Texture '" + (dto.Name ?? string.Empty) + "' has an empty pixel payload.");
			}

			string name = string.IsNullOrEmpty(dto.Name) ? "Texture" : dto.Name;

			if (dto.Codec == TextureDto.UncompressedCodecId)
				return MaterializeRaw(dto, name);

			return MaterializeEncoded(dto, name);
		}

		private static Texture2D MaterializeRaw(ITextureDto dto, string name)
		{
			TextureFormat format;

			switch (dto.Channels)
			{
				case 1:
					format = TextureFormat.R8;
					break;

				case 3:
					format = TextureFormat.RGB24;
					break;

				case 4:
					format = TextureFormat.RGBA32;
					break;

				default:
					throw new AssetRuntimeException(
						"Texture '" + name + "' has an unsupported channel count "
						+ dto.Channels + " for a raw pixel payload (supported: 1, 3, 4).");
			}

			if (dto.Width <= 0 || dto.Height <= 0)
			{
				throw new AssetRuntimeException(
					"Texture '" + name + "' has invalid dimensions "
					+ dto.Width + "x" + dto.Height + ".");
			}

			int expectedBytes = dto.Width * dto.Height * dto.Channels;

			if (dto.Pixels.Length != expectedBytes)
			{
				throw new AssetRuntimeException(
					"Texture '" + name + "' pixel payload is " + dto.Pixels.Length
					+ " bytes; " + expectedBytes + " expected ("
					+ dto.Width + "x" + dto.Height + "x" + dto.Channels + ").");
			}

			Texture2D texture = new Texture2D(dto.Width, dto.Height, format, false);

			texture.name = name;

			texture.LoadRawTextureData(dto.Pixels);

			texture.Apply();

			return texture;
		}

		private static Texture2D MaterializeEncoded(ITextureDto dto, string name)
		{
			// Encoded image stream: dimensions/format are decided by the decoder;
			// a 2x2 placeholder is the documented starting point for LoadImage.
			Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);

			texture.name = name;

			if (!ImageConversion.LoadImage(texture, dto.Pixels, false))
			{
				Object.Destroy(texture);

				throw new AssetRuntimeException(
					"Texture '" + name + "' could not be decoded from its '"
					+ (dto.Codec ?? string.Empty) + "' payload (expected an encoded "
					+ "image stream Unity's image loader understands: PNG/JPEG/TGA/EXR…).");
			}

			return texture;
		}
	}
}
