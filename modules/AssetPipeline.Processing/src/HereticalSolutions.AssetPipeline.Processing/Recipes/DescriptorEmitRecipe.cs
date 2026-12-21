using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>descriptor.emit</c>: the typed descriptor emitter. Consumes every
	/// product in the store and emits one <see cref="ManifestFragmentDto"/>
	/// product: entry assignments with deterministically derived guids
	/// (MD5(sourceGuid + "/" + product name)) and measured serialized sizes,
	/// plus dependency edges resolved from product dependency names to guids.
	/// </summary>
	public sealed class DescriptorEmitRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "descriptor.emit";

		/// <summary>Conventional name of the emitted fragment product.</summary>
		public const string FragmentProductName = "_descriptor";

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

			string sourceBaseName = RawName(context.SourceVirtualPath);

			// Deterministic guid per product (sub-asset derivation).
			var guidByName = new Dictionary<string, Guid>(StringComparer.Ordinal);

			for (int i = 0; i < all.Count; i++)
			{
				Product product = all[i];

				if (guidByName.ContainsKey(product.Name))
				{
					throw new RecipeException(
						RecipeId,
						RecipeId,
						null,
						new InvalidOperationException(
							"descriptor.emit: duplicate product name '" + product.Name + "'."));
				}

				guidByName.Add(product.Name, context.Guids.Derive(context.SourceGuid, product.Name));
			}

			// Fragments do not describe themselves; they describe the products.
			var entries = new List<ManifestFragmentEntryDto>(all.Count);

			var dependencies = new List<ManifestFragmentDependencyDto>();

			for (int i = 0; i < all.Count; i++)
			{
				Product product = all[i];

				string archivePath = "/" + sourceBaseName + "/" + product.Name;

				entries.Add(new ManifestFragmentEntryDto(
					guidByName[product.Name],
					product.Name,
					product.TypeTag,
					archivePath,
					product.Size));

				Guid from = guidByName[product.Name];

				for (int d = 0; d < product.Dependencies.Length; d++)
				{
					Guid to;

					if (!guidByName.TryGetValue(product.Dependencies[d], out to))
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new InvalidOperationException(
								"descriptor.emit: product '" + product.Name + "' depends on unknown product '"
								+ product.Dependencies[d] + "'."));
					}

					dependencies.Add(new ManifestFragmentDependencyDto(from, to));
				}
			}

			// Deterministic ordering: entries by path (ordinal), dependencies by
			// (from, to) — the archive builder sorts again, but the fragment
			// itself must be byte-deterministic for the derived cache.
			SortEntries(entries);

			SortDependencies(dependencies);

			var fragment = new ManifestFragmentDto(
				sourceBaseName,
				entries.ToArray(),
				dependencies.ToArray(),
				new ManifestFragmentChainlinkDto[0]);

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

		/// <summary>
		/// The archive path segment a source's products bake under:
		/// <c>"/" + RawName(sourceVirtualPath) + "/" + productName</c>. This is
		/// the canonical source→products mapping — tooling (e.g. a manifest-drift
		/// auditor) must use it instead of re-deriving the rule.
		/// </summary>
		public static string RawName(string virtualPath)
		{
			if (string.IsNullOrEmpty(virtualPath))
				return string.Empty;

			int slash = virtualPath.LastIndexOf('/');

			string file = slash >= 0 ? virtualPath.Substring(slash + 1) : virtualPath;

			int dot = file.LastIndexOf('.');

			return dot > 0 ? file.Substring(0, dot) : file;
		}

		private static void SortEntries(List<ManifestFragmentEntryDto> entries)
		{
			for (int i = 1; i < entries.Count; i++)
			{
				ManifestFragmentEntryDto value = entries[i];

				int j = i - 1;

				while (j >= 0 && string.CompareOrdinal(entries[j].Path, value.Path) > 0)
				{
					entries[j + 1] = entries[j];

					j--;
				}

				entries[j + 1] = value;
			}
		}

		private static void SortDependencies(List<ManifestFragmentDependencyDto> dependencies)
		{
			for (int i = 1; i < dependencies.Count; i++)
			{
				ManifestFragmentDependencyDto value = dependencies[i];

				int j = i - 1;

				while (j >= 0 && Compare(dependencies[j], value) > 0)
				{
					dependencies[j + 1] = dependencies[j];

					j--;
				}

				dependencies[j + 1] = value;
			}
		}

		private static int Compare(ManifestFragmentDependencyDto a, ManifestFragmentDependencyDto b)
		{
			int from = CompareGuids(a.From, b.From);

			if (from != 0)
				return from;

			return CompareGuids(a.To, b.To);
		}

		private static int CompareGuids(Guid a, Guid b)
		{
			return string.CompareOrdinal(a.ToString("N"), b.ToString("N"));
		}
	}
}
