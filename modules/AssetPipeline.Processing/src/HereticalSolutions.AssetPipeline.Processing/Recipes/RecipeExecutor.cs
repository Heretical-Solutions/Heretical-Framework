using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.Cache;
using HereticalSolutions.AssetPipeline.Processing.DTOs;
using HereticalSolutions.AssetPipeline.Processing.Importers;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Executes a <see cref="RecipeGraph"/> over one imported source:
	/// topological order (Kahn, ordinal tie-breaks — deterministic), per-node
	/// derived-cache keys, input resolution against the product store, and
	/// failure isolation (a failing node is wrapped in a typed
	/// <see cref="RecipeException"/>; downstream dependents are skipped; sibling
	/// branches complete).
	/// </summary>
	public sealed class RecipeExecutor
	{
		/// <summary>One failing node's record inside an execution result.</summary>
		public sealed class NodeFailure
		{
			/// <summary>The failed node id.</summary>
			public string NodeId;

			/// <summary>The typed recipe failure.</summary>
			public RecipeException Exception;
		}

		/// <summary>The outcome of executing a graph over one source.</summary>
		public sealed class ExecutionResult
		{
			/// <summary>Products accumulated in the store (deterministic insertion order).</summary>
			public IReadOnlyList<Product> Products;

			/// <summary>Node ids whose recipes actually ran (cache misses).</summary>
			public HashSet<string> Ran;

			/// <summary>Node ids served from the derived cache (hits).</summary>
			public HashSet<string> CacheHits;

			/// <summary>Node ids skipped because an upstream node failed.</summary>
			public HashSet<string> Skipped;

			/// <summary>Failures in deterministic node order.</summary>
			public List<NodeFailure> Failures;

			/// <summary>Cache keys per executed node id.</summary>
			public Dictionary<string, ulong> KeysByNode;

			/// <summary>True when no node failed.</summary>
			public bool Success
			{
				get { return Failures.Count == 0; }
			}
		}

		private sealed class ProductStore : IProductStore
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
				if (product == null)
					throw new ArgumentNullException(nameof(product));

				int existing;

				if (byName.TryGetValue(product.Name, out existing))
				{
					// Refinement semantics: a downstream recipe that re-emits a
					// product under the same name REPLACES it in place
					// (deterministic; position in insertion order is kept). This
					// is the transform-recipe shape — material.resolve consumes
					// "mat" and emits the resolved "mat".
					OnReplaced(existing, products[existing]);

					products[existing] = product;

					return;
				}

				byName.Add(product.Name, products.Count);

				products.Add(product);
			}

			public void Truncate(int count)
			{
				for (int i = count; i < products.Count; i++)
					byName.Remove(products[i].Name);

				products.RemoveRange(count, products.Count - count);
			}

			// ---- per-run tracking (cache diff + failure rollback) ----

			private bool tracking;

			private readonly List<KeyValuePair<int, Product>> runReplacements
				= new List<KeyValuePair<int, Product>>();

			public void BeginRun()
			{
				tracking = true;

				runReplacements.Clear();
			}

			/// <summary>
			/// Returns the run's diff: products added since <paramref name="addedSince"/>
			/// plus the NEW values of products replaced during the run. This is
			/// exactly the state a cache hit must re-inject (via Add, which
			/// replaces or appends) to reproduce the run's post-state.
			/// </summary>
			public Product[] CompleteRun(int addedSince)
			{
				tracking = false;

				int added = products.Count - addedSince;

				var diff = new Product[added + runReplacements.Count];

				for (int i = 0; i < added; i++)
					diff[i] = products[addedSince + i];

				for (int i = 0; i < runReplacements.Count; i++)
					diff[added + i] = products[runReplacements[i].Key];

				runReplacements.Clear();

				return diff;
			}

			/// <summary>
			/// Rolls the run back: replaced entries are restored to their original
			/// values and additions are truncated. A failed node leaves no trace.
			/// </summary>
			public void RollbackRun(int addedSince)
			{
				tracking = false;

				for (int i = runReplacements.Count - 1; i >= 0; i--)
					products[runReplacements[i].Key] = runReplacements[i].Value;

				runReplacements.Clear();

				Truncate(addedSince);
			}

			private void TrackReplacement(int index, Product oldValue)
			{
				if (!tracking)
					return;

				for (int i = 0; i < runReplacements.Count; i++)
				{
					if (runReplacements[i].Key == index)
						return; // first replacement wins (original value kept)
				}

				runReplacements.Add(new KeyValuePair<int, Product>(index, oldValue));
			}

			private void OnReplaced(int index, Product oldValue)
			{
				TrackReplacement(index, oldValue);
			}
		}

		private sealed class RecipeContext : IRecipeContext
		{
			private readonly IReadOnlyList<Product>[] boundInputs;

			public RecipeContext(
				Guid sourceGuid,
				string sourceVirtualPath,
				IImportedDocument document,
				string parameters,
				IRecipeGuidDeriver guids,
				IReadOnlyList<Product>[] boundInputs,
				IProductStore products)
			{
				SourceGuid = sourceGuid;
				SourceVirtualPath = sourceVirtualPath;
				Document = document;
				Parameters = parameters;
				Guids = guids;
				this.boundInputs = boundInputs;
				Products = products;
			}

			public Guid SourceGuid { get; }

			public string SourceVirtualPath { get; }

			public IImportedDocument Document { get; }

			public string Parameters { get; }

			public IRecipeGuidDeriver Guids { get; }

			public IProductStore Products { get; }

			public IReadOnlyList<Product> GetInputs(int slotIndex)
			{
				if (slotIndex < 0 || slotIndex >= boundInputs.Length)
					throw new ArgumentOutOfRangeException(nameof(slotIndex));

				return boundInputs[slotIndex] ?? EmptyInputs;
			}

			private static readonly Product[] EmptyInputs = new Product[0];
		}

		private readonly DerivedCacheStore cache;

		private readonly IRecipeGuidDeriver guidDeriver;

		/// <summary>Creates the executor.</summary>
		/// <param name="cache">Derived cache (may be null — a cacheless executor reruns everything).</param>
		/// <param name="guidDeriver">Deterministic guid deriver (default: <see cref="SubAssetGuidDeriver"/>).</param>
		public RecipeExecutor(DerivedCacheStore cache = null, IRecipeGuidDeriver guidDeriver = null)
		{
			this.cache = cache;
			this.guidDeriver = guidDeriver ?? SubAssetGuidDeriver.Instance;
		}

		/// <summary>
		/// Executes <paramref name="graph"/> over the imported source. Cache hits
		/// re-inject the cached products without running the recipe; failures are
		/// collected (never thrown mid-run) so sibling branches complete.
		/// </summary>
		public ExecutionResult Execute(
			RecipeGraph graph,
			ImportSource source,
			IImportedDocument document,
			IImportContext importContext)
		{
			if (graph == null)
				throw new ArgumentNullException(nameof(graph));

			if (source == null)
				throw new ArgumentNullException(nameof(source));

			// Audits the graph and yields the deterministic execution order.
			string[] order = graph.GetExecutionOrder();

			ulong sourceContentHash;

			source.Stream.Position = 0;

			using (MemoryStream copy = new MemoryStream())
			{
				source.Stream.CopyTo(copy);

				sourceContentHash = DerivedCacheKeys.HashBytes(copy.ToArray());

				source.Stream.Position = 0;
			}

			var store = new ProductStore();

			var result = new ExecutionResult
			{
				Products = store.Products,
				Ran = new HashSet<string>(StringComparer.Ordinal),
				CacheHits = new HashSet<string>(StringComparer.Ordinal),
				Skipped = new HashSet<string>(StringComparer.Ordinal),
				Failures = new List<NodeFailure>(),
				KeysByNode = new Dictionary<string, ulong>(StringComparer.Ordinal),
			};

			var failedNodes = new HashSet<string>(StringComparer.Ordinal);

			for (int i = 0; i < order.Length; i++)
			{
				string nodeId = order[i];

				RecipeNode node = graph.GetNode(nodeId);

				// A node whose upstream failed is skipped (the branch is dead);
				// sibling branches still run (failure isolation).
				bool upstreamFailed = false;

				for (int u = 0; u < node.Upstreams.Length; u++)
				{
					if (failedNodes.Contains(node.Upstreams[u]))
					{
						upstreamFailed = true;

						break;
					}
				}

				if (upstreamFailed)
				{
					result.Skipped.Add(nodeId);

					failedNodes.Add(nodeId); // the skip propagates downstream

					continue;
				}

				// Cache key: source content hash | recipe id | version | params |
				// upstream keys (binding order is part of the node definition).
				ulong[] upstreamKeys = new ulong[node.Upstreams.Length];

				for (int u = 0; u < node.Upstreams.Length; u++)
					upstreamKeys[u] = result.KeysByNode[node.Upstreams[u]];

				ulong key = DerivedCacheKeys.Compute(
					sourceContentHash,
					node.Recipe.Id,
					node.Recipe.Version,
					node.Parameters,
					upstreamKeys);

				result.KeysByNode.Add(nodeId, key);

				Product[] cached;

				if (cache != null && cache.TryGet(key, out cached))
				{
					result.CacheHits.Add(nodeId);

					for (int p = 0; p < cached.Length; p++)
						store.Add(cached[p]);

					continue;
				}

				result.Ran.Add(nodeId);

				// Resolve inputs against the store (typed slots; failures to bind
				// are recipe failures, not executor crashes).
				IReadOnlyList<Product>[] boundInputs = null;

				string bindFailure = BindInputs(node, store, out boundInputs);

				if (bindFailure != null)
				{
					result.Failures.Add(new NodeFailure
					{
						NodeId = nodeId,
						Exception = new RecipeException(node.Recipe.Id, nodeId, upstreamKeys,
							new InvalidOperationException(bindFailure)),
					});

					failedNodes.Add(nodeId);

					continue;
				}

				var context = new RecipeContext(
					source.Guid,
					source.VirtualPath,
					document,
					node.Parameters,
					guidDeriver,
					boundInputs,
					store);

				int storeCountBefore = store.Products.Count;

				store.BeginRun();

				IReadOnlyList<Product> emitted;

				try
				{
					emitted = node.Recipe.Run(context);
				}
				catch (RecipeException recipeException)
				{
					store.RollbackRun(storeCountBefore);

					result.Failures.Add(new NodeFailure
					{
						NodeId = nodeId,
						Exception = recipeException,
					});

					failedNodes.Add(nodeId);

					continue;
				}
				catch (Exception exception)
				{
					store.RollbackRun(storeCountBefore);

					result.Failures.Add(new NodeFailure
					{
						NodeId = nodeId,
						Exception = new RecipeException(node.Recipe.Id, nodeId, upstreamKeys, exception),
					});

					failedNodes.Add(nodeId);

					continue;
				}

				// The cache diff: additions + replacements of this run (exactly
				// the state a cache hit must re-inject to reproduce it).
				Product[] runDiff = store.CompleteRun(storeCountBefore);

				if (cache != null)
					cache.Store(key, node.Recipe.Id, node.Recipe.Version, runDiff);
			}

			return result;
		}

		// ------------------------------------------------------------------
		// Input binding
		// ------------------------------------------------------------------

		private static string BindInputs(
			RecipeNode node,
			ProductStore store,
			out IReadOnlyList<Product>[] boundInputs)
		{
			IReadOnlyList<RecipeInput> slots = node.Recipe.Inputs;

			boundInputs = new IReadOnlyList<Product>[slots.Count];

			for (int i = 0; i < slots.Count; i++)
			{
				RecipeInput slot = slots[i];

				switch (slot.Kind)
				{
					case ERecipeInputKind.Document:
						// The document itself is ambient context; the slot binds
						// to no products (GetInputs returns empty for it).
						boundInputs[i] = null;
						break;

					case ERecipeInputKind.AllProducts:
						boundInputs[i] = store.Products;
						break;

					case ERecipeInputKind.Products:
					{
						var matches = new List<Product>();

						IReadOnlyList<Product> all = store.Products;

						for (int p = 0; p < all.Count; p++)
						{
							Product product = all[p];

							if (product.Dto == null)
								continue;

							if (slot.ExpectedKind.HasValue
								&& product.Dto.Kind != slot.ExpectedKind.Value)
							{
								continue;
							}

							matches.Add(product);
						}

						if (matches.Count == 0 && !slot.Optional)
						{
							return "Recipe '" + node.Recipe.Id + "' (node '" + node.NodeId
								+ "') found no inputs for slot " + i + " (kind Products"
								+ (slot.ExpectedKind.HasValue ? ", expected " + slot.ExpectedKind.Value : string.Empty)
								+ ").";
						}

						boundInputs[i] = matches;

						break;
					}

					default:
						return "Recipe '" + node.Recipe.Id + "' (node '" + node.NodeId
							+ "') has an unknown input slot kind " + slot.Kind + ".";
				}
			}

			return null;
		}
	}
}
