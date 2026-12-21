using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.Importers;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Per-run recipe context: the resolved inputs, the node's parameter string,
	/// the source identity, the deterministic guid deriver, and the product store
	/// the run writes into. Recipes never open files.
	/// </summary>
	public interface IRecipeContext
	{
		/// <summary>Tracker-assigned guid of the source this pipeline run belongs to.</summary>
		Guid SourceGuid { get; }

		/// <summary>Virtual path of the source (identity/logging).</summary>
		string SourceVirtualPath { get; }

		/// <summary>
		/// The imported document (set for <see cref="ERecipeInputKind.Document"/>
		/// inputs and as ambient context for every other input).
		/// </summary>
		IImportedDocument Document { get; }

		/// <summary>Node parameter string (deterministic; part of the cache key).</summary>
		string Parameters { get; }

		/// <summary>Deterministic guid derivation (never Guid.NewGuid).</summary>
		IRecipeGuidDeriver Guids { get; }

		/// <summary>
		/// Inputs resolved for this node, in <see cref="IRecipe.Inputs"/> slot
		/// order. Document slots bind the document; product slots bind the resolved
		/// upstream products; AllProducts slots bind the whole store at run time.
		/// </summary>
		IReadOnlyList<Product> GetInputs(int slotIndex);

		/// <summary>The product store this run writes into.</summary>
		IProductStore Products { get; }
	}
}
