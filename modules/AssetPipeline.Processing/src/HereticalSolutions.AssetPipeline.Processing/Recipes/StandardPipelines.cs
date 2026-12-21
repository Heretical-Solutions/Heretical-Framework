using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Standard recipe pipeline shapes (the built-in families) and the recipe-set
	/// content hash recorded in the archive header — a runtime can detect
	/// archive/toolchain skew.
	/// </summary>
	public static class StandardPipelines
	{
		/// <summary>
		/// Builds the standard per-source graph:
		/// <code>
		///   import.split → texture.compress? → material.resolve → scene.compose
		///                → descriptor.emit ↗ (all products)
		///                → variant.emit    ↗ (all products; when variants given)
		/// </code>
		/// </summary>
		/// <param name="compressHintEnabled">
		/// The per-source texture compression hint; when false,
		/// <c>texture.compress</c> is not part of the graph at all (the toggle
		/// removes the node entirely, so untoggled sources never pay for it).
		/// </param>
		/// <param name="compressCodec">Codec parameter for the compress node.</param>
		/// <param name="variantParameters">
		/// <c>variant.emit</c> parameter string (see <see cref="VariantEmitRecipe"/>);
		/// null/empty omits the node.
		/// </param>
		public static RecipeGraph BuildPerSourceGraph(
			bool compressHintEnabled,
			string compressCodec = null,
			string variantParameters = null)
		{
			var graph = new RecipeGraph();

			graph.Add(new ImportSplitRecipe(), "import.split");

			string lastTypedNode = "import.split";

			if (compressHintEnabled)
			{
				graph.Add(
					new TextureCompressRecipe(hintEnabled: true),
					"texture.compress",
					new[] { "import.split" },
					"codec=" + (compressCodec ?? NoneTextureCodec.CodecId));

				lastTypedNode = "texture.compress";
			}

			graph.Add(new MaterialResolveRecipe(), "material.resolve", new[] { lastTypedNode });

			graph.Add(new SceneComposeRecipe(), "scene.compose", new[] { "material.resolve" });

			graph.Add(new DescriptorEmitRecipe(), "descriptor.emit", new[] { "scene.compose" });

			if (!string.IsNullOrEmpty(variantParameters))
			{
				graph.Add(new VariantEmitRecipe(), "variant.emit", new[] { "descriptor.emit" }, variantParameters);
			}

			return graph;
		}

		/// <summary>
		/// Computes the recipe-set content hash (xxHash64 over each registered
		/// recipe's id+version, sorted by id): recorded in the archive header so
		/// a runtime can detect archive/toolchain skew.
		/// </summary>
		public static ulong ComputeRecipeSetHash(IEnumerable<IRecipe> recipes)
		{
			var ids = new List<string>();

			var byId = new Dictionary<string, int>(System.StringComparer.Ordinal);

			foreach (IRecipe recipe in recipes)
				byId[recipe.Id] = recipe.Version;

			foreach (KeyValuePair<string, int> pair in byId)
				ids.Add(pair.Key);

			ids.Sort(System.StringComparer.Ordinal);

			var hash = Archives.XxHash64.Create();

			for (int i = 0; i < ids.Count; i++)
			{
				byte[] idBytes = System.Text.Encoding.UTF8.GetBytes(ids[i]);

				hash.Update(idBytes, 0, idBytes.Length);

				byte[] versionBytes = System.BitConverter.GetBytes(byId[ids[i]]);

				if (!System.BitConverter.IsLittleEndian)
					System.Array.Reverse(versionBytes);

				hash.Update(versionBytes, 0, versionBytes.Length);
			}

			return hash.FinalizeHash();
		}
	}
}
