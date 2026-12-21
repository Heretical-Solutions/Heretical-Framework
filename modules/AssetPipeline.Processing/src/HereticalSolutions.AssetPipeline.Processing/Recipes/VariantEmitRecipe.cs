using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>variant.emit</c>: authors chainlink records — explicit manifest data,
	/// never mount-time side effects. Consumes the whole product store and emits
	/// one <see cref="ManifestFragmentDto"/> whose chainlink contributions come
	/// from the node's deterministic parameter string:
	/// <code>
	///   link=hero:hero_mesh@0,hero_mesh_alt@10;link=other:a@0,b@1
	/// </code>
	/// Variant product names must exist in the store (validated loudly — a
	/// missing target is a bake failure, a "missing chainlink target").
	/// </summary>
	public sealed class VariantEmitRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "variant.emit";

		/// <summary>Conventional name of the emitted fragment product.</summary>
		public const string FragmentProductName = "_variants";

		private static readonly RecipeInput[] InputSlots =
		{
			new RecipeInput(ERecipeInputKind.AllProducts),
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
			IReadOnlyList<Product> all = context.GetInputs(0);

			var knownProducts = new HashSet<string>(StringComparer.Ordinal);

			for (int i = 0; i < all.Count; i++)
				knownProducts.Add(all[i].Name);

			// Parse "link=name:product@priority,product@priority;link=...".
			var chainlinks = new List<ManifestFragmentChainlinkDto>();

			if (!string.IsNullOrEmpty(context.Parameters))
			{
				string[] linkClauses = context.Parameters.Split(';');

				for (int i = 0; i < linkClauses.Length; i++)
				{
					string clause = linkClauses[i];

					if (clause.Length == 0)
						continue;

					if (!clause.StartsWith("link=", StringComparison.Ordinal))
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new InvalidOperationException(
								"variant.emit: malformed clause '" + clause
								+ "' (expected 'link=name:product@priority,...')."));
					}

					int colon = clause.IndexOf(':', 5);

					if (colon < 0)
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new InvalidOperationException(
								"variant.emit: malformed clause '" + clause + "' (missing ':')."));
					}

					string name = clause.Substring(5, colon - 5);

					if (name.Length == 0)
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new InvalidOperationException(
								"variant.emit: clause '" + clause + "' has an empty chainlink name."));
					}

					string[] variants = clause.Substring(colon + 1).Split(',');

					for (int v = 0; v < variants.Length; v++)
					{
						string variant = variants[v];

						int at = variant.IndexOf('@');

						if (at <= 0 || at == variant.Length - 1)
						{
							throw new RecipeException(
								RecipeId,
								RecipeId,
								null,
								new InvalidOperationException(
									"variant.emit: malformed variant '" + variant
									+ "' (expected 'product@priority')."));
						}

						string productName = variant.Substring(0, at);

						int priority;

						if (!int.TryParse(
							variant.Substring(at + 1),
							System.Globalization.NumberStyles.Integer,
							System.Globalization.CultureInfo.InvariantCulture,
							out priority))
						{
							throw new RecipeException(
								RecipeId,
								RecipeId,
								null,
								new InvalidOperationException(
									"variant.emit: variant '" + variant + "' has a non-integer priority."));
						}

						// Missing chainlink targets are bake failures.
						if (!knownProducts.Contains(productName))
						{
							throw new RecipeException(
								RecipeId,
								RecipeId,
								null,
								new InvalidOperationException(
									"variant.emit: chainlink '" + name + "' targets unknown product '"
									+ productName + "'."));
						}

						chainlinks.Add(new ManifestFragmentChainlinkDto(
							name,
							priority,
							context.Guids.Derive(context.SourceGuid, productName)));
					}
				}
			}

			// Deterministic ordering: by name, then priority, then guid.
			SortChainlinks(chainlinks);

			var fragment = new ManifestFragmentDto(
				FragmentProductName,
				new ManifestFragmentEntryDto[0],
				new ManifestFragmentDependencyDto[0],
				chainlinks.ToArray());

			byte[] payload = DtoBinarySerializer.Serialize(fragment);

			var fragmentProduct = new Product(
				FragmentProductName,
				DtoBinarySerializer.TypeTagFor(EDtoKind.ManifestFragment),
				payload,
				fragment,
				null);

			context.Products.Add(fragmentProduct);

			return new[] { fragmentProduct };
		}

		private static void SortChainlinks(List<ManifestFragmentChainlinkDto> chainlinks)
		{
			for (int i = 1; i < chainlinks.Count; i++)
			{
				ManifestFragmentChainlinkDto value = chainlinks[i];

				int j = i - 1;

				while (j >= 0 && Compare(chainlinks[j], value) > 0)
				{
					chainlinks[j + 1] = chainlinks[j];

					j--;
				}

				chainlinks[j + 1] = value;
			}
		}

		private static int Compare(ManifestFragmentChainlinkDto a, ManifestFragmentChainlinkDto b)
		{
			int byName = string.CompareOrdinal(a.Name, b.Name);

			if (byName != 0)
				return byName;

			if (a.Priority != b.Priority)
				return a.Priority.CompareTo(b.Priority);

			return string.CompareOrdinal(a.Guid.ToString("N"), b.Guid.ToString("N"));
		}
	}
}
