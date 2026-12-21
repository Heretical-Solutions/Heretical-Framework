using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Texture codec seam for <c>texture.compress</c>: the codec is a recipe
	/// parameter behind a codec interface. Codecs transform the pixel payload;
	/// the codec id is recorded on the resulting texture DTO. Additional codecs
	/// (e.g. BC7, KTX2/Basis) register through the same interface when a project
	/// needs them; only <see cref="NoneTextureCodec"/> ships.
	/// </summary>
	public interface ITextureCodec
	{
		/// <summary>Codec id recorded on the output DTO (e.g. "none", "bc7").</summary>
		string CodecId { get; }

		/// <summary>Encodes the texture; deterministic and allocation-explicit.</summary>
		ITextureDto Encode(ITextureDto texture);
	}

	/// <summary>
	/// The <c>none</c> codec: identity pass-through (raw pixels). The only
	/// shipped codec — it exists so the toggleable recipe exercises the full
	/// encode path deterministically without an external dependency.
	/// </summary>
	public sealed class NoneTextureCodec : ITextureCodec
	{
		/// <summary>Codec id.</summary>
		public const string CodecId = "none";

		/// <summary>Shared instance (stateless).</summary>
		public static readonly NoneTextureCodec Instance = new NoneTextureCodec();

		private NoneTextureCodec()
		{
		}

		/// <inheritdoc/>
		string ITextureCodec.CodecId
		{
			get { return CodecId; }
		}

		/// <inheritdoc/>
		public ITextureDto Encode(ITextureDto texture)
		{
			// Identity: the payload is already raw pixels; only the recorded
			// codec id is normalized.
			if (texture.Codec == CodecId)
				return texture;

			return new TextureDto(
				texture.Name,
				texture.Width,
				texture.Height,
				texture.Channels,
				CodecId,
				texture.Pixels);
		}
	}
}
