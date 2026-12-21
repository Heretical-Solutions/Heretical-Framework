using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// A deterministic, versioned processing recipe. Bumping
	/// <see cref="Version"/> invalidates existing cache entries (the version is
	/// part of the derived-cache key).
	///
	/// <para><b>Determinism contract:</b> recipes are pure functions over their
	/// context — no timestamps, no dictionary-order iteration leaks into output
	/// ordering, no Guid.NewGuid (use <see cref="IRecipeContext.Guids"/>).
	/// Every registered recipe is run twice over fixed inputs and must produce
	/// byte-identical outputs.</para>
	/// </summary>
	public interface IRecipe
	{
		/// <summary>Stable recipe id (e.g. "import.split", "texture.compress").</summary>
		string Id { get; }

		/// <summary>Recipe version; bumping invalidates cache entries.</summary>
		int Version { get; }

		/// <summary>Typed input slots (document nodes or products).</summary>
		IReadOnlyList<RecipeInput> Inputs { get; }

		/// <summary>
		/// Runs the recipe deterministically and emits products (buffer + type
		/// tag). Implementations add their products to
		/// <see cref="IRecipeContext.Products"/> and return the ones they added.
		/// </summary>
		IReadOnlyList<Product> Run(IRecipeContext context);
	}
}
