using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.AssetPipeline.Processing;
using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Recipe engine tests: DAG registration rules, topological execution
	/// order, cache hits, failure isolation (typed RecipeException, sibling
	/// branches complete), and the built-in recipes.
	/// </summary>
	[TestFixture]
	public class RecipeEngineTests
	{
		private sealed class ConstantProductRecipe : IRecipe
		{
			private readonly string id;

			private readonly string productName;

			private readonly byte fill;

			public ConstantProductRecipe(string id, string productName, byte fill)
			{
				this.id = id;

				this.productName = productName;

				this.fill = fill;
			}

			public string Id
			{
				get { return id; }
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
				var product = new Product(productName, "Raw", new[] { fill }, null, null);

				context.Products.Add(product);

				return new[] { product };
			}
		}

		private sealed class FailingRecipe : IRecipe
		{
			public string Id
			{
				get { return "test.fail"; }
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
				throw new InvalidOperationException("deliberate test failure");
			}
		}

		private sealed class CountingRecipe : IRecipe
		{
			public int RunCount;

			public string Id
			{
				get { return "test.count"; }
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
				RunCount++;

				var product = new Product("counted", "Raw", new[] { (byte)RunCount }, null, null);

				context.Products.Add(product);

				return new[] { product };
			}
		}

		private static ImportSource Source(byte[] bytes)
		{
			return new ImportSource(
				"/src/asset.bin",
				new MemoryStream(bytes, false),
				ArchiveTestHelpers.DeterministicGuid(900));
		}

		// --------------------------------------------------------------
		// Graph
		// --------------------------------------------------------------

		[Test]
		public void Graph_DuplicateNodeId_RejectedAtRegistration()
		{
			var graph = new RecipeGraph();

			graph.Add(new ConstantProductRecipe("a", "pa", 1), "node-a");

			Assert.Throws<RecipeGraphException>(
				() => graph.Add(new ConstantProductRecipe("b", "pb", 2), "node-a"));
		}

		[Test]
		public void Graph_UnknownUpstream_RejectedByAudit()
		{
			var graph = new RecipeGraph();

			graph.Add(new ConstantProductRecipe("a", "pa", 1), "node-a", new[] { "ghost" });

			// Registration is declarative; the audit (which the executor always
			// runs first) rejects unknown upstreams before any node executes.
			Assert.Throws<RecipeGraphException>(() => graph.GetExecutionOrder());

			var executor = new RecipeExecutor();

			Assert.Throws<RecipeGraphException>(
				() => executor.Execute(graph, Source(new byte[] { 1 }), null, null));
		}

		[Test]
		public void Graph_Cycle_RejectedByAudit()
		{
			var graph = new RecipeGraph();

			// a consumes b, b consumes a — registration is declarative, the
			// audit rejects the cycle before any node executes.
			graph.Add(new ConstantProductRecipe("r1", "p1", 1), "a", new[] { "b" });
			graph.Add(new ConstantProductRecipe("r2", "p2", 2), "b", new[] { "a" });

			Assert.Throws<RecipeGraphException>(() => graph.GetExecutionOrder());

			var executor = new RecipeExecutor();

			Assert.Throws<RecipeGraphException>(
				() => executor.Execute(graph, Source(new byte[] { 1 }), null, null));
		}

		[Test]
		public void Graph_SelfConsumption_RejectedAtRegistration()
		{
			var graph = new RecipeGraph();

			Assert.Throws<RecipeGraphException>(
				() => graph.Add(new ConstantProductRecipe("a", "pa", 1), "node-a", new[] { "node-a" }));
		}

		[Test]
		public void Graph_TopologicalOrder_RespectsDependencies()
		{
			var graph = new RecipeGraph();

			// Registration order is declarative — 'c' may be added before 'b'.
			graph.Add(new ConstantProductRecipe("r1", "p1", 1), "a");
			graph.Add(new ConstantProductRecipe("r2", "p2", 2), "c", new[] { "b" });
			graph.Add(new ConstantProductRecipe("r3", "p3", 3), "b", new[] { "a" });

			string[] order = graph.GetExecutionOrder();

			int indexA = Array.IndexOf(order, "a");
			int indexB = Array.IndexOf(order, "b");
			int indexC = Array.IndexOf(order, "c");

			Assert.Less(indexA, indexB);
			Assert.Less(indexB, indexC);
		}

		// --------------------------------------------------------------
		// Executor
		// --------------------------------------------------------------

		[Test]
		public void Executor_RunsAllNodes_ProducesAllProducts()
		{
			var graph = new RecipeGraph();

			graph.Add(new ConstantProductRecipe("r1", "p1", 1), "a");
			graph.Add(new ConstantProductRecipe("r2", "p2", 2), "b", new[] { "a" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 5 }), null, null);

			Assert.IsTrue(result.Success);
			Assert.AreEqual(2, result.Products.Count);
			Assert.AreEqual(2, result.Ran.Count);
			Assert.AreEqual(0, result.CacheHits.Count);
		}

		[Test]
		public void Executor_CacheHit_SkipsRecipeRun()
		{
			string cacheDir = Path.Combine(Path.GetTempPath(), "ap3exec-" + Guid.NewGuid().ToString("N"));

			try
			{
				var cache = new DerivedCacheStore(cacheDir);

				var counting = new CountingRecipe();

				RecipeGraph BuildGraph()
				{
					var graph = new RecipeGraph();

					graph.Add(counting, "count");

					return graph;
				}

				var executor = new RecipeExecutor(cache);

				RecipeExecutor.ExecutionResult first = executor.Execute(BuildGraph(), Source(new byte[] { 1 }), null, null);

				Assert.IsTrue(first.Success);
				Assert.AreEqual(1, counting.RunCount);

				RecipeExecutor.ExecutionResult second = executor.Execute(BuildGraph(), Source(new byte[] { 1 }), null, null);

				Assert.IsTrue(second.Success);
				Assert.AreEqual(1, counting.RunCount, "second run must be served from the cache");
				Assert.IsTrue(second.CacheHits.Contains("count"));

				// And the products are still there (re-injected from the cache).
				Assert.AreEqual(1, second.Products.Count);
				Assert.AreEqual("counted", second.Products[0].Name);
			}
			finally
			{
				if (Directory.Exists(cacheDir))
					Directory.Delete(cacheDir, true);
			}
		}

		[Test]
		public void Executor_FailingNode_TypedException_SiblingBranchCompletes()
		{
			var graph = new RecipeGraph();

			// a (fails) → b (skipped); c (independent sibling) still completes.
			graph.Add(new FailingRecipe(), "a");
			graph.Add(new ConstantProductRecipe("rb", "pb", 2), "b", new[] { "a" });
			graph.Add(new ConstantProductRecipe("rc", "pc", 3), "c");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 9 }), null, null);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Failures.Count);
			Assert.AreEqual("a", result.Failures[0].NodeId);
			Assert.IsInstanceOf<RecipeException>(result.Failures[0].Exception);

			RecipeException exception = result.Failures[0].Exception;

			Assert.AreEqual("test.fail", exception.RecipeId);

			// The dependent was skipped; the sibling ran.
			Assert.IsTrue(result.Skipped.Contains("b"));
			Assert.IsTrue(result.Ran.Contains("c"));
			Assert.AreEqual(1, result.Products.Count);
			Assert.AreEqual("pc", result.Products[0].Name);

			// The failing node's partial products are rolled back (none here,
			// but the exception message carries the input hashes).
			StringAssert.Contains("input hashes", exception.Message);
		}

		[Test]
		public void Executor_FailingTransform_RollsBackReplacements()
		{
			// A recipe that replaces an existing product and THEN throws must
			// leave the original value intact (no partial writes into the store).
			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 })), "seed");
			graph.Add(new ReplaceThenFailRecipe(), "fail", new[] { "seed" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);

			// The store still holds the ORIGINAL tex (the replacement was rolled back).
			var tex = result.Products[0].Dto as TextureDto;

			Assert.IsNotNull(tex);
			Assert.AreEqual(1, tex.Pixels[0], "original pixel data intact after rollback");
		}

		[Test]
		public void Executor_TransformCacheHit_ReinjectsReplacement()
		{
			string cacheDir = Path.Combine(Path.GetTempPath(), "ap3refine-" + Guid.NewGuid().ToString("N"));

			try
			{
				var cache = new DerivedCacheStore(cacheDir);

				RecipeGraph BuildGraph()
				{
					var graph = new RecipeGraph();

					graph.Add(new SeedProductRecipe(new TextureDto("tex", 1, 1, 3, "none", new byte[] { 5, 6, 7 })), "seed");
					graph.Add(new RewritePixelRecipe(), "rewrite", new[] { "seed" });

					return graph;
				}

				var executor = new RecipeExecutor(cache);

				RecipeExecutor.ExecutionResult first = executor.Execute(BuildGraph(), Source(new byte[] { 3 }), null, null);

				Assert.IsTrue(first.Success);

				var texFirst = first.Products[0].Dto as TextureDto;

				Assert.AreEqual(42, texFirst.Pixels[0], "rewrite ran");

				RecipeExecutor.ExecutionResult second = executor.Execute(BuildGraph(), Source(new byte[] { 3 }), null, null);

				Assert.IsTrue(second.Success);
				Assert.IsTrue(second.CacheHits.Contains("rewrite"));

				var texSecond = second.Products[0].Dto as TextureDto;

				Assert.AreEqual(42, texSecond.Pixels[0], "cache hit re-injected the replacement");
			}
			finally
			{
				if (Directory.Exists(cacheDir))
					Directory.Delete(cacheDir, true);
			}
		}

		private sealed class ReplaceThenFailRecipe : IRecipe
		{
			public string Id
			{
				get { return "test.replace-fail"; }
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
				var replacement = new TextureDto("tex", 9, 9, 3, "none", new byte[] { 99, 99, 99 });

				context.Products.Add(new Product(
					"tex",
					"Texture",
					DtoBinarySerializer.Serialize(replacement),
					replacement,
					null));

				throw new InvalidOperationException("fails after replacing");
			}
		}

		private sealed class RewritePixelRecipe : IRecipe
		{
			public string Id
			{
				get { return "test.rewrite"; }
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
				var rewritten = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 42, 6, 7 });

				var product = new Product(
					"tex",
					"Texture",
					DtoBinarySerializer.Serialize(rewritten),
					rewritten,
					null);

				context.Products.Add(product);

				return new[] { product };
			}
		}

		// --------------------------------------------------------------
		// Built-in recipes
		// --------------------------------------------------------------

		[Test]
		public void ImportSplit_EmitsOneProductPerDocumentNode()
		{
			var registry = new AssetImporterRegistry();

			registry.Register(new PpmImporter());

			byte[] ppm = BuildPpm(1, 1, new byte[] { 10, 20, 30 });

			var source = new ImportSource(
				"/src/tex.ppm",
				new MemoryStream(ppm, false),
				ArchiveTestHelpers.DeterministicGuid(901));

			IImportedDocument document = registry.Import(source, null);

			var graph = new RecipeGraph();

			graph.Add(new ImportSplitRecipe(), "import.split");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, source, document, null);

			Assert.IsTrue(result.Success);
			Assert.AreEqual(1, result.Products.Count);
			Assert.AreEqual("tex", result.Products[0].Name);
			Assert.AreEqual("Texture", result.Products[0].TypeTag);
			Assert.IsInstanceOf<TextureDto>(result.Products[0].Dto);
		}

		[Test]
		public void MaterialResolve_RejectsDanglingTextureSlot()
		{
			var material = new MaterialDto(
				"mat",
				new MaterialPropertyDto[0],
				new[] { new TextureSlotDto("albedo", "missing_texture") });

			// Feed the store through a seeding recipe, then resolve.
			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(material), "seed");
			graph.Add(new MaterialResolveRecipe(), "resolve", new[] { "seed" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);
			Assert.IsInstanceOf<RecipeException>(result.Failures[0].Exception);
			StringAssert.Contains("missing_texture", result.Failures[0].Exception.Message);
		}

		[Test]
		public void MaterialResolve_NormalizesSlotOrder_Deterministically()
		{
			var material = new MaterialDto(
				"mat",
				new MaterialPropertyDto[0],
				new[]
				{
					new TextureSlotDto("zzz", "tex"),
					new TextureSlotDto("aaa", "tex"),
				});

			var texture = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 });

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(material), "seed-mat");
			graph.Add(new SeedProductRecipe(texture), "seed-tex", new[] { "seed-mat" });
			graph.Add(new MaterialResolveRecipe(), "resolve", new[] { "seed-tex" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsTrue(result.Success);

			// material.resolve REPLACES "mat" in place (refinement semantics).
			MaterialDto resolved = null;

			for (int i = 0; i < result.Products.Count; i++)
			{
				var candidate = result.Products[i].Dto as MaterialDto;

				if (candidate != null && candidate.Name == "mat")
					resolved = candidate;
			}

			Assert.IsNotNull(resolved);
			Assert.AreEqual("aaa", resolved.TextureSlots[0].Slot);
			Assert.AreEqual("zzz", resolved.TextureSlots[1].Slot);
		}

		[Test]
		public void TextureCompress_Untoggled_PassesThroughUncompressed()
		{
			var texture = new TextureDto("tex", 2, 1, 3, "none", new byte[] { 1, 2, 3, 4, 5, 6 });

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(texture), "seed");
			graph.Add(new TextureCompressRecipe(hintEnabled: false), "compress", new[] { "seed" }, "codec=none");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsTrue(result.Success);

			var output = result.Products[result.Products.Count - 1].Dto as TextureDto;

			Assert.AreEqual("none", output.Codec);
			Assert.AreEqual(6, output.Pixels.Length);
		}

		[Test]
		public void TextureCompress_UnknownCodec_FailsLoudly()
		{
			var texture = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 });

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(texture), "seed");
			graph.Add(new TextureCompressRecipe(hintEnabled: true), "compress", new[] { "seed" }, "codec=bc7");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("bc7", result.Failures[0].Exception.Message);
		}

		[Test]
		public void SceneCompose_RejectsMissingMeshReference()
		{
			var scene = new SceneDto(
				"scene",
				new SceneNodeDto[0],
				new[] { "ghost_mesh" },
				new string[0],
				new string[0],
				null);

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(scene), "seed");
			graph.Add(new SceneComposeRecipe(), "compose", new[] { "seed" });

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("ghost_mesh", result.Failures[0].Exception.Message);
		}

		[Test]
		public void DescriptorEmit_DerivesDeterministicGuids_AndDependencyEdges()
		{
			Guid sourceGuid = ArchiveTestHelpers.DeterministicGuid(902);

			var material = new MaterialDto(
				"mat",
				new MaterialPropertyDto[0],
				new[] { new TextureSlotDto("albedo", "tex") });

			var texture = new TextureDto("tex", 1, 1, 3, "none", new byte[] { 1, 2, 3 });

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(texture), "seed-tex");
			graph.Add(new SeedProductRecipe(material), "seed-mat", new[] { "seed-tex" });
			graph.Add(new DescriptorEmitRecipe(), "descriptor.emit", new[] { "seed-mat" });

			var executor = new RecipeExecutor();

			var source = new ImportSource("/src/hero.ppm", new MemoryStream(new byte[] { 1 }), sourceGuid);

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, source, null, null);

			Assert.IsTrue(result.Success);

			var fragment = result.Products[result.Products.Count - 1].Dto as ManifestFragmentDto;

			Assert.IsNotNull(fragment);
			Assert.AreEqual(2, fragment.Entries.Length);

			// Entries sorted by path.
			Assert.AreEqual("/hero/mat", fragment.Entries[0].Path);
			Assert.AreEqual("/hero/tex", fragment.Entries[1].Path);

			// Guids are the deterministic sub-asset derivation.
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "mat"), fragment.Entries[0].Guid);
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "tex"), fragment.Entries[1].Guid);

			// Dependency edge: mat → tex (the texture slot).
			Assert.AreEqual(1, fragment.Dependencies.Length);
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "mat"), fragment.Dependencies[0].From);
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "tex"), fragment.Dependencies[0].To);

			// Sizes are measured from the serialized payloads.
			Assert.Greater(fragment.Entries[0].EstimatedBytes, 0);
		}

		[Test]
		public void VariantEmit_WritesChainlinkRecords_FromParameters()
		{
			var texture = new TextureDto("hero", 1, 1, 3, "none", new byte[] { 1, 2, 3 });
			var textureAlt = new TextureDto("hero_alt", 1, 1, 3, "none", new byte[] { 4, 5, 6 });

			Guid sourceGuid = ArchiveTestHelpers.DeterministicGuid(903);

			var graph = new RecipeGraph();

			graph.Add(new SeedProductRecipe(texture), "seed-a");
			graph.Add(new SeedProductRecipe(textureAlt), "seed-b", new[] { "seed-a" });
			graph.Add(
				new VariantEmitRecipe(),
				"variant.emit",
				new[] { "seed-b" },
				"link=hero:hero@0,hero_alt@10");

			var executor = new RecipeExecutor();

			var source = new ImportSource("/src/hero.ppm", new MemoryStream(new byte[] { 1 }), sourceGuid);

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, source, null, null);

			Assert.IsTrue(result.Success);

			var fragment = result.Products[result.Products.Count - 1].Dto as ManifestFragmentDto;

			Assert.IsNotNull(fragment);
			Assert.AreEqual(2, fragment.Chainlinks.Length);

			// Sorted by priority.
			Assert.AreEqual("hero", fragment.Chainlinks[0].Name);
			Assert.AreEqual(0, fragment.Chainlinks[0].Priority);
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "hero"), fragment.Chainlinks[0].Guid);
			Assert.AreEqual(10, fragment.Chainlinks[1].Priority);
			Assert.AreEqual(SubAssetGuid.Derive(sourceGuid, "hero_alt"), fragment.Chainlinks[1].Guid);
		}

		[Test]
		public void VariantEmit_MissingTarget_FailsLoudly()
		{
			var graph = new RecipeGraph();

			graph.Add(new VariantEmitRecipe(), "variant.emit", null, "link=hero:ghost@0");

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(graph, Source(new byte[] { 1 }), null, null);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("ghost", result.Failures[0].Exception.Message);
		}

		// --------------------------------------------------------------
		// Helpers
		// --------------------------------------------------------------

		private sealed class SeedProductRecipe : IRecipe
		{
			private readonly IDto dto;

			public SeedProductRecipe(IDto dto)
			{
				this.dto = dto;
			}

			public string Id
			{
				get { return "test.seed"; }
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
				byte[] payload = DtoBinarySerializer.Serialize(dto);

				var product = new Product(
					dto.Name,
					DtoBinarySerializer.TypeTagFor(dto.Kind),
					payload,
					dto,
					dto.DependencyNames);

				context.Products.Add(product);

				return new[] { product };
			}
		}

		internal static byte[] BuildPpm(int width, int height, byte[] raster)
		{
			using (var stream = new MemoryStream())
			{
				byte[] header = Encoding.ASCII.GetBytes(
					"P6\n" + width + " " + height + "\n255\n");

				stream.Write(header, 0, header.Length);
				stream.Write(raster, 0, raster.Length);

				return stream.ToArray();
			}
		}
	}
}
