using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>import.split</c>: the source-document split step — consumes the
	/// imported document and emits one product per document node, preserving
	/// each node's serialized payload and its name-based intra-document
	/// dependencies.
	/// </summary>
	public sealed class ImportSplitRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "import.split";

		private static readonly RecipeInput[] InputSlots =
		{
			new RecipeInput(ERecipeInputKind.Document),
		};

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
			if (context.Document == null)
			{
				throw new RecipeException(
					RecipeId,
					RecipeId,
					null,
					new System.InvalidOperationException(
						"import.split requires an imported document in the recipe context."));
			}

			var emitted = new List<Product>(context.Document.Nodes.Count);

			for (int i = 0; i < context.Document.Nodes.Count; i++)
			{
				Importers.ImportedNode node = context.Document.Nodes[i];

				string typeTag = node.Dto != null
					? DtoBinarySerializer.TypeTagFor(node.Dto.Kind)
					: DtoBinarySerializer.TypeTagFor(EDtoKind.Raw);

				var product = new Product(
					node.Name,
					typeTag,
					node.Data,
					node.Dto,
					node.Dependencies);

				context.Products.Add(product);

				emitted.Add(product);
			}

			return emitted;
		}
	}
}
