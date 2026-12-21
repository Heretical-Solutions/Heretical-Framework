using System;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Deterministic sub-asset guid derivation exposed to recipes. Recipes never
	/// mint guids and never call Guid.NewGuid; they derive identity through this
	/// seam so identical inputs produce identical guids.
	/// </summary>
	public interface IRecipeGuidDeriver
	{
		/// <summary>
		/// Derives the guid of a product emitted for the given source and
		/// sub-asset path (typically <c>MD5(sourceGuid + "/" + subPath)</c>).
		/// </summary>
		Guid Derive(Guid sourceGuid, string subAssetPath);
	}

	/// <summary>
	/// Default deriver: <see cref="SubAssetGuid"/>.
	/// </summary>
	public sealed class SubAssetGuidDeriver : IRecipeGuidDeriver
	{
		/// <summary>Shared instance (stateless).</summary>
		public static readonly SubAssetGuidDeriver Instance = new SubAssetGuidDeriver();

		private SubAssetGuidDeriver()
		{
		}

		/// <inheritdoc/>
		public Guid Derive(Guid sourceGuid, string subAssetPath)
		{
			return SubAssetGuid.Derive(sourceGuid, subAssetPath);
		}
	}
}
