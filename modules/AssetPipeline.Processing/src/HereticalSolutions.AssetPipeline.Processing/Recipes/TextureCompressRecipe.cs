using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>texture.compress</c>: a SEPARATE, TOGGLEABLE recipe — never a global
	/// pipeline step. Per-source toggle: the per-source processing hint
	/// <see cref="ProcessingHintKeys.TextureCompress"/> must be <c>"true"</c>;
	/// the codec is a recipe parameter (<c>codec=none</c>, the only shipped
	/// codec). Sources without the hint pass through uncompressed.
	///
	/// <para><see cref="ITextureCodec"/> is the codec interface: additional
	/// codecs (BC7, KTX2/Basis or console formats) register the same way when a
	/// project needs them. A source hinted with an unregistered codec fails
	/// loudly (a typed <see cref="RecipeException"/>), never silently.</para>
	/// </summary>
	public sealed class TextureCompressRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "texture.compress";

		private static readonly RecipeInput[] InputSlots =
		{
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Texture, optional: true),
		};

		private readonly IReadOnlyDictionary<string, ITextureCodec> codecs;

		private readonly bool hintEnabled;

		/// <summary>Creates the recipe.</summary>
		/// <param name="codecs">Registered codecs by id (default: <see cref="NoneTextureCodec"/> only).</param>
		/// <param name="hintEnabled">
		/// The per-source processing hint (<see cref="ProcessingHintKeys.TextureCompress"/>).
		/// When false the recipe passes every texture through uncompressed.
		/// </param>
		public TextureCompressRecipe(
			IReadOnlyDictionary<string, ITextureCodec> codecs = null,
			bool hintEnabled = false)
		{
			if (codecs == null)
			{
				var defaults = new Dictionary<string, ITextureCodec>(System.StringComparer.Ordinal);

				defaults.Add(NoneTextureCodec.CodecId, NoneTextureCodec.Instance);

				codecs = defaults;
			}

			this.codecs = codecs;

			this.hintEnabled = hintEnabled;
		}

		/// <inheritdoc/>
		public string Id
		{
			get { return RecipeId; }
		}

		/// <inheritdoc/>
		public int Version
		{
			get { return 1; }
		}

		/// <inheritdoc/>
		public IReadOnlyList<RecipeInput> Inputs
		{
			get { return InputSlots; }
		}

		/// <inheritdoc/>
		public IReadOnlyList<Product> Run(IRecipeContext context)
		{
			IReadOnlyList<Product> inputs = context.GetInputs(0);

			var emitted = new List<Product>(inputs.Count);

			for (int i = 0; i < inputs.Count; i++)
			{
				Product input = inputs[i];

				var texture = input.Dto as ITextureDto;

				if (texture == null)
					continue;

				ITextureDto output = texture;

				// Per-source toggle: only hinted sources are compressed.
				if (hintEnabled)
				{
					string codecId = ParseCodecParameter(context.Parameters);

					ITextureCodec codec;

					if (!codecs.TryGetValue(codecId, out codec))
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new System.InvalidOperationException(
								"texture.compress: codec '" + codecId + "' is not registered. "
								+ "Shipped codecs: none."));
					}

					output = codec.Encode(texture);
				}

				byte[] payload = DtoBinarySerializer.Serialize(output);

				var product = new Product(
					texture.Name,
					DtoBinarySerializer.TypeTagFor(EDtoKind.Texture),
					payload,
					output,
					input.Dependencies);

				context.Products.Add(product);

				emitted.Add(product);
			}

			return emitted;
		}

		private static string ParseCodecParameter(string parameters)
		{
			if (!string.IsNullOrEmpty(parameters))
			{
				string[] pairs = parameters.Split('&');

				for (int i = 0; i < pairs.Length; i++)
				{
					int equals = pairs[i].IndexOf('=');

					if (equals <= 0)
						continue;

					if (string.Equals(
						pairs[i].Substring(0, equals),
						"codec",
						System.StringComparison.Ordinal))
					{
						return pairs[i].Substring(equals + 1);
					}
				}
			}

			return NoneTextureCodec.CodecId;
		}
	}

	/// <summary>
	/// Per-source processing hint keys (tracker metadata / bake-request sidecar
	/// hints). Hints are strings so they survive metadata round trips without
	/// schema churn.
	/// </summary>
	public static class ProcessingHintKeys
	{
		/// <summary>
		/// Opt-in texture compression toggle (<c>"true"</c>/<c>"false"</c>).
		/// Sources without the hint pass through uncompressed.
		/// </summary>
		public const string TextureCompress = "texture.compress";
	}
}
