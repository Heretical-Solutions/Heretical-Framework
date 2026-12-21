using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>material.resolve</c>: consumes material + texture products, validates
	/// every texture-slot reference against the available texture set (a dangling
	/// slot is a typed failure — never silently kept), and re-emits each material
	/// with slots normalized in ordinal order. Guid-edge embedding into the
	/// manifest is descriptor.emit's job; this recipe fixes the SLOT data the
	/// descriptor is built from.
	/// </summary>
	public sealed class MaterialResolveRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "material.resolve";

		private static readonly RecipeInput[] InputSlots =
		{
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Material, optional: true),
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Texture, optional: true),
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
			IReadOnlyList<Product> materials = context.GetInputs(0);

			IReadOnlyList<Product> textures = context.GetInputs(1);

			var availableTextures = new HashSet<string>(System.StringComparer.Ordinal);

			for (int i = 0; i < textures.Count; i++)
				availableTextures.Add(textures[i].Name);

			var emitted = new List<Product>(materials.Count);

			for (int i = 0; i < materials.Count; i++)
			{
				var material = materials[i].Dto as IMaterialDto;

				if (material == null)
					continue;

				TextureSlotDto[] slots = material.TextureSlots;

				// Dangling slot references fail loudly (typed failure).
				for (int s = 0; s < slots.Length; s++)
				{
					if (!availableTextures.Contains(slots[s].TextureName))
					{
						throw new RecipeException(
							RecipeId,
							RecipeId,
							null,
							new System.InvalidOperationException(
								"material.resolve: material '" + material.Name + "' references unknown texture '"
								+ slots[s].TextureName + "' in slot '" + slots[s].Slot + "'."));
					}
				}

				// Deterministic normalization: slots sorted by slot name.
				TextureSlotDto[] sortedSlots = (TextureSlotDto[])slots.Clone();

				SortSlotsByName(sortedSlots);

				IMaterialDto output = material;

				bool orderChanged = false;

				for (int s = 0; s < slots.Length; s++)
				{
					if (!string.Equals(slots[s].Slot, sortedSlots[s].Slot, System.StringComparison.Ordinal)
						|| !string.Equals(slots[s].TextureName, sortedSlots[s].TextureName, System.StringComparison.Ordinal))
					{
						orderChanged = true;

						break;
					}
				}

				if (orderChanged)
				{
					output = new MaterialDto(
						material.Name,
						material.Properties,
						sortedSlots);
				}

				byte[] payload = DtoBinarySerializer.Serialize(output);

				var product = new Product(
					material.Name,
					DtoBinarySerializer.TypeTagFor(EDtoKind.Material),
					payload,
					output,
					materials[i].Dependencies);

				context.Products.Add(product);

				emitted.Add(product);
			}

			return emitted;
		}

		private static void SortSlotsByName(TextureSlotDto[] slots)
		{
			// Insertion sort (small arrays; no LINQ, no closures).
			for (int i = 1; i < slots.Length; i++)
			{
				TextureSlotDto value = slots[i];

				int j = i - 1;

				while (j >= 0 && string.CompareOrdinal(slots[j].Slot, value.Slot) > 0)
				{
					slots[j + 1] = slots[j];

					j--;
				}

				slots[j + 1] = value;
			}
		}
	}
}
