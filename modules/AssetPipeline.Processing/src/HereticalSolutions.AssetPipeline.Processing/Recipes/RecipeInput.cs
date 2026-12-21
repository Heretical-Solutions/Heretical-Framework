using System;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// One typed recipe input slot: which kind of payload the recipe consumes.
	/// </summary>
	public enum ERecipeInputKind
	{
		/// <summary>The full imported document (the <c>import.split</c> shape).</summary>
		Document = 0,

		/// <summary>
		/// Every product in the product store — the recipe's upstream dependencies
		/// are resolved by the executor across all matching upstream nodes
		/// (the terminal-recipe shape: <c>descriptor.emit</c>, <c>variant.emit</c>).
		/// </summary>
		AllProducts = 1,

		/// <summary>Typed DTO products of the declared expected kind.</summary>
		Products = 2,
	}

	/// <summary>
	/// A typed input slot of a recipe: document nodes or products.
	/// </summary>
	public sealed class RecipeInput
	{
		/// <summary>Creates the slot.</summary>
		/// <param name="kind">Which payload kind this slot consumes.</param>
		/// <param name="expectedKind">
		/// For <see cref="ERecipeInputKind.Products"/>: the DTO kind accepted; null
		/// accepts any typed product.
		/// </param>
		/// <param name="optional">Optional slots bind to nothing instead of failing.</param>
		public RecipeInput(ERecipeInputKind kind, EDtoKind? expectedKind = null, bool optional = false)
		{
			Kind = kind;
			ExpectedKind = expectedKind;
			Optional = optional;
		}

		/// <summary>Which payload kind this slot consumes.</summary>
		public ERecipeInputKind Kind { get; }

		/// <summary>Accepted DTO kind for product slots (null = any typed product).</summary>
		public EDtoKind? ExpectedKind { get; }

		/// <summary>Optional slots bind to nothing instead of failing.</summary>
		public bool Optional { get; }
	}
}
