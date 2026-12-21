using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Standard pipeline builder tests: the per-source graph shapes (the
	/// compression toggle removes the node entirely; variants append the emit
	/// node) and the recipe-set content hash (deterministic, registration-order
	/// independent, sensitive to recipe version bumps).
	/// </summary>
	[TestFixture]
	public class StandardPipelinesTests
	{
		[Test]
		public void BuildPerSourceGraph_WithoutCompressionHint_OmitsCompressNode()
		{
			RecipeGraph graph = StandardPipelines.BuildPerSourceGraph(compressHintEnabled: false);

			List<string> ids = NodeIds(graph);

			CollectionAssert.AreEqual(
				new[] { "import.split", "material.resolve", "scene.compose", "descriptor.emit" },
				ids);

			CollectionAssert.DoesNotContain(ids, "texture.compress");
			CollectionAssert.DoesNotContain(ids, "variant.emit");

			Assert.AreEqual(
				"import.split",
				graph.GetNode("material.resolve").Upstreams[0]);
		}

		[Test]
		public void BuildPerSourceGraph_WithCompressionHint_ChainsCompressAfterImport()
		{
			RecipeGraph graph = StandardPipelines.BuildPerSourceGraph(compressHintEnabled: true);

			List<string> ids = NodeIds(graph);

			CollectionAssert.AreEqual(
				new[] { "import.split", "texture.compress", "material.resolve", "scene.compose", "descriptor.emit" },
				ids);

			Assert.AreEqual("codec=none", graph.GetNode("texture.compress").Parameters);
			Assert.AreEqual(
				"texture.compress",
				graph.GetNode("material.resolve").Upstreams[0]);
		}

		[Test]
		public void BuildPerSourceGraph_WithVariants_AppendsVariantEmit()
		{
			RecipeGraph graph = StandardPipelines.BuildPerSourceGraph(
				compressHintEnabled: false,
				compressCodec: null,
				variantParameters: "link=hero:tex@0");

			List<string> ids = NodeIds(graph);

			CollectionAssert.AreEqual(
				new[] { "import.split", "material.resolve", "scene.compose", "descriptor.emit", "variant.emit" },
				ids);

			Assert.AreEqual("link=hero:tex@0", graph.GetNode("variant.emit").Parameters);
			Assert.AreEqual(
				"descriptor.emit",
				graph.GetNode("variant.emit").Upstreams[0]);
		}

		[Test]
		public void ComputeRecipeSetHash_IsDeterministicAndOrderIndependent()
		{
			IRecipe[] ordered =
			{
				new ImportSplitRecipe(),
				new TextureCompressRecipe(),
				new MaterialResolveRecipe(),
				new SceneComposeRecipe(),
				new DescriptorEmitRecipe(),
			};

			IRecipe[] shuffled =
			{
				new DescriptorEmitRecipe(),
				new MaterialResolveRecipe(),
				new ImportSplitRecipe(),
				new SceneComposeRecipe(),
				new TextureCompressRecipe(),
			};

			ulong hashA = StandardPipelines.ComputeRecipeSetHash(ordered);
			ulong hashB = StandardPipelines.ComputeRecipeSetHash(shuffled);

			Assert.AreEqual(hashA, hashB);
			Assert.AreNotEqual(0UL, hashA);
		}

		[Test]
		public void ComputeRecipeSetHash_VersionBump_ChangesHash()
		{
			ulong v1 = StandardPipelines.ComputeRecipeSetHash(new IRecipe[] { new VersionedRecipe(1) });
			ulong v2 = StandardPipelines.ComputeRecipeSetHash(new IRecipe[] { new VersionedRecipe(2) });

			Assert.AreNotEqual(v1, v2);
		}

		private static List<string> NodeIds(RecipeGraph graph)
		{
			var ids = new List<string>();

			for (int i = 0; i < graph.Nodes.Count; i++)
				ids.Add(graph.Nodes[i].NodeId);

			return ids;
		}

		private sealed class VersionedRecipe : IRecipe
		{
			private readonly int version;

			public VersionedRecipe(int version)
			{
				this.version = version;
			}

			public string Id
			{
				get { return "test.versioned"; }
			}

			public int Version
			{
				get { return version; }
			}

			public IReadOnlyList<RecipeInput> Inputs
			{
				get { return new RecipeInput[0]; }
			}

			public IReadOnlyList<Product> Run(IRecipeContext context)
			{
				throw new InvalidOperationException("never run; only the id+version feed the hash");
			}
		}
	}
}