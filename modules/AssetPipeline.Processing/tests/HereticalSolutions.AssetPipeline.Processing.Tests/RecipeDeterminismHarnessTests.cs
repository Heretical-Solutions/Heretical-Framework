using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Recipe determinism contract harness: runs every registered built-in
	/// recipe TWICE over fixed inputs and asserts byte-identical product
	/// sequences (names, tags, payload bytes). A recipe that leaks timestamps,
	/// Guid.NewGuid, or dictionary-order iteration into its outputs fails here.
	/// </summary>
	[TestFixture]
	public class RecipeDeterminismHarnessTests
	{
		private sealed class HarnessStore : IProductStore
		{
			private readonly List<Product> products = new List<Product>();

			private readonly Dictionary<string, int> byName
				= new Dictionary<string, int>(StringComparer.Ordinal);

			public IReadOnlyList<Product> Products
			{
				get { return products; }
			}

			public Product Get(string name)
			{
				int index;

				if (name != null && byName.TryGetValue(name, out index))
					return products[index];

				return null;
			}

			public void Add(Product product)
			{
				int existing;

				if (byName.TryGetValue(product.Name, out existing))
				{
					products[existing] = product;

					return;
				}

				byName.Add(product.Name, products.Count);

				products.Add(product);
			}
		}

		private sealed class HarnessContext : IRecipeContext
		{
			private readonly IReadOnlyList<Product>[] inputs;

			public HarnessContext(
				Guid sourceGuid,
				string sourceVirtualPath,
				string parameters,
				IReadOnlyList<Product>[] inputs,
				IProductStore products)
			{
				SourceGuid = sourceGuid;
				SourceVirtualPath = sourceVirtualPath;
				Parameters = parameters;
				this.inputs = inputs;
				Products = products;
			}

			public Guid SourceGuid { get; }

			public string SourceVirtualPath { get; }

			public IImportedDocument Document
			{
				get { return null; }
			}

			public string Parameters { get; }

			public IRecipeGuidDeriver Guids
			{
				get { return SubAssetGuidDeriver.Instance; }
			}

			public IProductStore Products { get; }

			public IReadOnlyList<Product> GetInputs(int slotIndex)
			{
				if (slotIndex < 0 || slotIndex >= inputs.Length)
					throw new ArgumentOutOfRangeException(nameof(slotIndex));

				return inputs[slotIndex] ?? EmptyInputs;
			}

			private static readonly Product[] EmptyInputs = new Product[0];
		}

		private static readonly Guid HarnessGuid = ArchiveTestHelpers.DeterministicGuid(4242);

		/// <summary>Fixed fixture products every typed recipe consumes.</summary>
		private static Product[] FixtureProducts()
		{
			var texture = new TextureDto("tex", 2, 1, 3, "none", new byte[] { 1, 2, 3, 4, 5, 6 });

			var material = new MaterialDto(
				"mat",
				new[]
				{
					MaterialPropertyDto.CreateScalar("metallic", 0.5f),
					MaterialPropertyDto.CreateColor("tint", 1f, 1f, 1f, 1f),
				},
				new[]
				{
					new TextureSlotDto("zzz-last", "tex"),
					new TextureSlotDto("albedo", "tex"),
				});

			var scene = new SceneDto(
				"scene",
				new[]
				{
					new SceneNodeDto(
						"root",
						System.Numerics.Matrix4x4.Identity,
						new[] { 0 },
						new string[0]),
				},
				new[] { "mesh" },
				new[] { "mat" },
				new string[0],
				null);

			var mesh = new MeshDto(
				"mesh",
				"mat",
				new[] { System.Numerics.Vector3.Zero, System.Numerics.Vector3.One },
				new System.Numerics.Vector3[0],
				new System.Numerics.Vector2[0],
				new[] { 0, 1, 0 },
				new BoneWeightDto[0]);

			IDto[] dtos = { texture, material, scene, mesh };

			var products = new Product[dtos.Length];

			for (int i = 0; i < dtos.Length; i++)
			{
				products[i] = new Product(
					dtos[i].Name,
					DtoBinarySerializer.TypeTagFor(dtos[i].Kind),
					DtoBinarySerializer.Serialize(dtos[i]),
					dtos[i],
					dtos[i].DependencyNames);
			}

			return products;
		}

		private static IReadOnlyList<Product>[] BindFor(IRecipe recipe, Product[] fixture)
		{
			var inputs = new IReadOnlyList<Product>[recipe.Inputs.Count];

			for (int i = 0; i < recipe.Inputs.Count; i++)
			{
				RecipeInput slot = recipe.Inputs[i];

				switch (slot.Kind)
				{
					case ERecipeInputKind.Document:
						inputs[i] = null;
						break;

					case ERecipeInputKind.AllProducts:
						inputs[i] = fixture;
						break;

					case ERecipeInputKind.Products:
						var matches = new List<Product>();

						for (int p = 0; p < fixture.Length; p++)
						{
							if (fixture[p].Dto == null)
								continue;

							if (slot.ExpectedKind.HasValue
								&& fixture[p].Dto.Kind != slot.ExpectedKind.Value)
							{
								continue;
							}

							matches.Add(fixture[p]);
						}

						inputs[i] = matches;
						break;
				}
			}

			return inputs;
		}

		private static string Fingerprint(IReadOnlyList<Product> products)
		{
			var builder = new System.Text.StringBuilder();

			for (int i = 0; i < products.Count; i++)
			{
				builder
					.Append(products[i].Name)
					.Append(':')
					.Append(products[i].TypeTag)
					.Append(':')
					.Append(products[i].Data.Length)
					.Append(':')
					.Append(Archives.XxHash64.Compute(products[i].Data).ToString("x16"))
					.Append('\n');
			}

			return builder.ToString();
		}

		[Test]
		public void EveryBuiltInRecipe_RunTwice_ProducesIdenticalOutputs()
		{
			IRecipe[] recipes =
			{
				new MaterialResolveRecipe(),
				new SceneComposeRecipe(),
				new TextureCompressRecipe(hintEnabled: true),
				new DescriptorEmitRecipe(),
				new VariantEmitRecipe(),
			};

			string[] parameters =
			{
				string.Empty,
				string.Empty,
				"codec=none",
				string.Empty,
				"link=hero:mesh@0,tex@10",
			};

			for (int r = 0; r < recipes.Length; r++)
			{
				string[] runs = new string[2];

				for (int run = 0; run < 2; run++)
				{
					Product[] fixture = FixtureProducts();

					var store = new HarnessStore();

					for (int i = 0; i < fixture.Length; i++)
						store.Add(fixture[i]);

					var context = new HarnessContext(
						HarnessGuid,
						"/src/hero.asset",
						parameters[r],
						BindFor(recipes[r], fixture),
						store);

					IReadOnlyList<Product> emitted = recipes[r].Run(context);

					runs[run] = Fingerprint(emitted);
				}

				Assert.AreEqual(runs[0], runs[1],
					"recipe '" + recipes[r].Id + "' violates the determinism contract");
			}
		}

		[Test]
		public void ImportSplit_RunTwice_ProducesIdenticalOutputs()
		{
			// import.split consumes a document; build a fixed one through the
			// PPM importer (the real import path).
			var registry = new AssetImporterRegistry();

			registry.Register(new PpmImporter());

			byte[] ppm = RecipeEngineTests.BuildPpm(1, 1, new byte[] { 7, 7, 7 });

			string[] runs = new string[2];

			for (int run = 0; run < 2; run++)
			{
				var source = new ImportSource(
					"/src/tex.ppm",
					new System.IO.MemoryStream(ppm, false),
					HarnessGuid);

				IImportedDocument document = registry.Import(source, null);

				var store = new HarnessStore();

				var context = new HarnessContext(
					HarnessGuid,
					"/src/tex.ppm",
					string.Empty,
					new IReadOnlyList<Product>[1],
					store);

				// Document is ambient context for import.split.
				var documentContext = new HarnessDocumentContext(context, document);

				IReadOnlyList<Product> emitted = new ImportSplitRecipe().Run(documentContext);

				runs[run] = Fingerprint(emitted);
			}

			Assert.AreEqual(runs[0], runs[1], "import.split must be deterministic");
		}

		private sealed class HarnessDocumentContext : IRecipeContext
		{
			private readonly IRecipeContext inner;

			private readonly IImportedDocument document;

			public HarnessDocumentContext(IRecipeContext inner, IImportedDocument document)
			{
				this.inner = inner;
				this.document = document;
			}

			public Guid SourceGuid
			{
				get { return inner.SourceGuid; }
			}

			public string SourceVirtualPath
			{
				get { return inner.SourceVirtualPath; }
			}

			public IImportedDocument Document
			{
				get { return document; }
			}

			public string Parameters
			{
				get { return inner.Parameters; }
			}

			public IRecipeGuidDeriver Guids
			{
				get { return inner.Guids; }
			}

			public IProductStore Products
			{
				get { return inner.Products; }
			}

			public IReadOnlyList<Product> GetInputs(int slotIndex)
			{
				return inner.GetInputs(slotIndex);
			}
		}
	}
}
