using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Descriptor-emit guard tests: the archive-path segment derivation
	/// (RawName), duplicate product names, and dependency names that do not
	/// resolve inside the product set — all loud typed failures. (The guid /
	/// dependency-edge / ordering happy path is covered by the re-hosted engine
	/// tests.)
	/// </summary>
	[TestFixture]
	public class DescriptorEmitGuardTests
	{
		[Test]
		public void RawName_KnownShapes()
		{
			Assert.AreEqual("hero", DescriptorEmitRecipe.RawName("/src/hero.ppm"));
			Assert.AreEqual("file", DescriptorEmitRecipe.RawName("dir/file"));
			Assert.AreEqual("a.tar", DescriptorEmitRecipe.RawName("a.tar.gz"));
			Assert.AreEqual(".hidden", DescriptorEmitRecipe.RawName(".hidden"));
			Assert.AreEqual("b.c", DescriptorEmitRecipe.RawName("/a/b.c.d"));
			Assert.AreEqual(string.Empty, DescriptorEmitRecipe.RawName(string.Empty));
			Assert.AreEqual(string.Empty, DescriptorEmitRecipe.RawName(null));
		}

		[Test]
		public void DuplicateProductName_FailsLoudly()
		{
			// The product store enforces unique names (refinement semantics), so
			// this exercises the recipe's own guard directly against a
			// duplicate-name input set: the recipe must not trust store
			// uniqueness.
			var recipe = new DescriptorEmitRecipe();

			var products = new List<Product>
			{
				new Product("dup", "Raw", new byte[] { 1 }, null, null),
				new Product("dup", "Raw", new byte[] { 2 }, null, null),
			};

			RecipeException exception = Assert.Throws<RecipeException>(
				() => recipe.Run(new TestContext(products)));

			StringAssert.Contains("duplicate product name 'dup'", exception.Message);
		}

		[Test]
		public void UnknownDependency_FailsLoudly()
		{
			var graph = new RecipeGraph();

			graph.Add(new OrphanDependencySeedRecipe(), "seed");
			graph.Add(new DescriptorEmitRecipe(), "descriptor.emit", new[] { "seed" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(
				graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);
			Assert.IsInstanceOf<RecipeException>(result.Failures[0].Exception);
			StringAssert.Contains("depends on unknown product 'ghost'", result.Failures[0].Exception.Message);
		}

		private static ImportSource Source(byte[] bytes)
		{
			return new ImportSource(
				"/src/hero.ppm",
				new MemoryStream(bytes, false),
				ArchiveTestHelpers.DeterministicGuid(942));
		}

		private sealed class OrphanDependencySeedRecipe : IRecipe
		{
			public string Id
			{
				get { return "test.seed-orphan"; }
			}

			public int Version
			{
				get { return 1; }
			}

			public IReadOnlyList<RecipeInput> Inputs
			{
				get { return new RecipeInput[0]; }
			}

			public IReadOnlyList<Product> Run(IRecipeContext context)
			{
				var product = new Product("a", "Raw", new byte[] { 1 }, null, new[] { "ghost" });

				context.Products.Add(product);

				return new[] { product };
			}
		}

		/// <summary>
		/// A minimal recipe context over a fixed product list, for exercising a
		/// recipe's own validation directly.
		/// </summary>
		private sealed class TestContext : IRecipeContext
		{
			private readonly List<Product> products;
			private readonly MiniStore store;

			public TestContext(List<Product> products)
			{
				this.products = products;
				this.store = new MiniStore();

				for (int i = 0; i < products.Count; i++)
					store.Add(products[i]);
			}

			public Guid SourceGuid
			{
				get { return ArchiveTestHelpers.DeterministicGuid(942); }
			}

			public string SourceVirtualPath
			{
				get { return "/src/hero.ppm"; }
			}

			public IImportedDocument Document
			{
				get { return null; }
			}

			public string Parameters
			{
				get { return null; }
			}

			public IRecipeGuidDeriver Guids
			{
				get { return SubAssetGuidDeriver.Instance; }
			}

			public IReadOnlyList<Product> GetInputs(int slotIndex)
			{
				return products;
			}

			public IProductStore Products
			{
				get { return store; }
			}
		}

		private sealed class MiniStore : IProductStore
		{
			private readonly List<Product> products = new List<Product>();

			public IReadOnlyList<Product> Products
			{
				get { return products; }
			}

			public Product Get(string name)
			{
				for (int i = 0; i < products.Count; i++)
					if (products[i].Name == name)
						return products[i];

				return null;
			}

			public void Add(Product product)
			{
				for (int i = 0; i < products.Count; i++)
				{
					if (products[i].Name == product.Name)
					{
						products[i] = product;
						return;
					}
				}

				products.Add(product);
			}
		}
	}
}