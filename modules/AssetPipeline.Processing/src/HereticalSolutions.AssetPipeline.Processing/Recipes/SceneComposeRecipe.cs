using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// <c>scene.compose</c>: consumes the scene products plus the resolved mesh /
	/// material / animation / skeleton products, validates that every name the
	/// scene references exists in the composed set, and re-emits each scene with
	/// its dependency list flattened to the composed products (the hierarchy
	/// product).
	/// </summary>
	public sealed class SceneComposeRecipe : IRecipe
	{
		/// <summary>Recipe id.</summary>
		public const string RecipeId = "scene.compose";

		private static readonly RecipeInput[] InputSlots =
		{
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Scene, optional: true),
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Mesh, optional: true),
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Material, optional: true),
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Animation, optional: true),
			new RecipeInput(ERecipeInputKind.Products, EDtoKind.Skeleton, optional: true),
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
			IReadOnlyList<Product> scenes = context.GetInputs(0);

			var available = new HashSet<string>(System.StringComparer.Ordinal);

			for (int slot = 1; slot <= 4; slot++)
			{
				IReadOnlyList<Product> products = context.GetInputs(slot);

				for (int i = 0; i < products.Count; i++)
					available.Add(products[i].Name);
			}

			var emitted = new List<Product>(scenes.Count);

			for (int i = 0; i < scenes.Count; i++)
			{
				var scene = scenes[i].Dto as ISceneDto;

				if (scene == null)
					continue;

				// Validate every referenced name exists in the composed set.
				ValidateReferences(scene, available);

				string[] dependencies = scene.DependencyNames;

				byte[] payload = DtoBinarySerializer.Serialize(scene);

				var product = new Product(
					scene.Name,
					DtoBinarySerializer.TypeTagFor(EDtoKind.Scene),
					payload,
					scene,
					dependencies);

				context.Products.Add(product);

				emitted.Add(product);
			}

			return emitted;
		}

		private static void ValidateReferences(ISceneDto scene, HashSet<string> available)
		{
			ValidateList(scene.Name, "mesh", scene.MeshNames, available);

			ValidateList(scene.Name, "material", scene.MaterialNames, available);

			ValidateList(scene.Name, "animation", scene.AnimationNames, available);

			if (!string.IsNullOrEmpty(scene.SkeletonName) && !available.Contains(scene.SkeletonName))
			{
				throw new RecipeException(
					RecipeId,
					RecipeId,
					null,
					new System.InvalidOperationException(
						"scene.compose: scene '" + scene.Name + "' references unknown skeleton '"
						+ scene.SkeletonName + "'."));
			}
		}

		private static void ValidateList(
			string sceneName,
			string kind,
			string[] names,
			HashSet<string> available)
		{
			for (int i = 0; i < names.Length; i++)
			{
				if (!available.Contains(names[i]))
				{
					throw new RecipeException(
						RecipeId,
						RecipeId,
						null,
						new System.InvalidOperationException(
							"scene.compose: scene '" + sceneName + "' references unknown " + kind
							+ " '" + names[i] + "'."));
				}
			}
		}
	}
}
