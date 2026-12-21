using System.Collections.Generic;

using UnityEngine;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Unity.Samples
{
	/// <summary>
	/// Procedurally generates the sample placeholder world (spec §3 sample
	/// driver): a grid of cells filled with primitive placeholder content
	/// (stretched cube towers in a deterministic palette), a baked
	/// in-memory manifest, and a populated
	/// <see cref="StreamingPrefabRegistry"/> — everything the
	/// <see cref="MonorailStreamingBootstrap"/> needs to run the
	/// direct-prefab backend without any authored assets.
	/// </summary>
	public sealed class MonorailSampleWorldGenerator : MonoBehaviour
	{
		[Header("World layout")]

		[SerializeField]
		[Tooltip("Cells per side (world is gridSize x gridSize cells).")]
		[Min(1)]
		private int gridSize = 16;

		[SerializeField]
		[Tooltip("World size of one cell (meters).")]
		[Min(1f)]
		private float cellSize = 48f;

		[SerializeField]
		[Tooltip("Placeholder towers per cell.")]
		[Range(1, 8)]
		private int towersPerCell = 2;

		[SerializeField]
		[Tooltip("Maximum tower height (meters).")]
		[Min(1f)]
		private float maxTowerHeight = 24f;

		[Header("Generation")]

		[SerializeField]
		[Tooltip("Deterministic seed for the placeholder content.")]
		private int seed = 1337;

		[SerializeField]
		[Tooltip("Baked per-cell memory estimate in bytes (drives the governor sample).")]
		private long estimatedBytesPerCell = 4L * 1024L * 1024L;

		[Header("Prefabs")]

		[SerializeField]
		[Tooltip("Palette size: how many distinct prefab variants the world uses (shared across cells).")]
		[Range(1, 16)]
		private int prefabVariantCount = 8;

		private StreamingPrefabRegistry registry;

		private StreamingManifest manifest;

		private Transform templateContainer;

		/// <summary>The generated registry (key → prefab).</summary>
		public StreamingPrefabRegistry Registry => registry;

		/// <summary>The baked in-memory manifest.</summary>
		public StreamingManifest Manifest => manifest;

		/// <summary>World extent (edge length in meters, centered on the generator).</summary>
		public float WorldExtent => gridSize * cellSize;

		/// <summary>
		/// Generates the world: prefab variants, the manifest, and the
		/// registry. Safe to call more than once (regenerates).
		/// </summary>
		public void Generate()
		{
			TeardownGenerated();

			templateContainer = new GameObject("_MonorailPrefabTemplates").transform;

			templateContainer.SetParent(transform, false);

			templateContainer.gameObject.SetActive(false);

			var palette = BuildPalette();

			var prefabs = BuildPrefabVariants(palette);

			var builder = new StreamingManifestBuilder();

			// One registry entry per prefab VARIANT (shared across cells);
			// cells reference variants by key.
			var registryEntries =
				new List<StreamingPrefabRegistry.Entry>(prefabs.Length);

			for (int i = 0; i < prefabs.Length; i++)
			{
				registryEntries.Add(new StreamingPrefabRegistry.Entry
				{
					Key = $"prefab_{i}",
					Prefab = prefabs[i],
				});
			}

			var rng = new System.Random(seed);

			float halfExtent = WorldExtent * 0.5f;

			for (int x = 0; x < gridSize; x++)
			{
				for (int z = 0; z < gridSize; z++)
				{
					string cellName = $"cell_{x}_{z}";

					float minX = x * cellSize - halfExtent;
					float minZ = z * cellSize - halfExtent;

					var bounds = new AABB3(
						new System.Numerics.Vector3(minX, 0f, minZ),
						new System.Numerics.Vector3(
							minX + cellSize,
							maxTowerHeight,
							minZ + cellSize));

					int variant = rng.Next(prefabs.Length);

					string key = $"prefab_{variant}";

					// The asset's world bounds are the cell's: the prefab is
					// placed at the cell center.
					var assets = new StreamingAssetEntry[]
					{
						new StreamingAssetEntry(
							key,
							"prefab",
							StreamingAssetRole.Geometry,
							estimatedBytesPerCell,
							in bounds),
					};

					builder.Add(
						cellName,
						null,
						0,
						in bounds,
						0f,
						estimatedBytesPerCell,
						assets,
						StreamingCellFlags.None);
				}
			}

			manifest = builder.Build();

			registry = ScriptableObject.CreateInstance<StreamingPrefabRegistry>();

			registry.name = "MonorailSampleRegistry";

			SetRegistryEntries(registry, registryEntries);
		}

		/// <summary>Destroys generated content and drops the registry/manifest.</summary>
		public void TeardownGenerated()
		{
			if (templateContainer != null)
			{
				if (Application.isPlaying)
					Destroy(templateContainer.gameObject);
				else
					DestroyImmediate(templateContainer.gameObject);

				templateContainer = null;
			}

			if (registry != null)
			{
				if (Application.isPlaying)
					Destroy(registry);
				else
					DestroyImmediate(registry);

				registry = null;
			}

			manifest = null;
		}

		private Material[] BuildPalette()
		{
			Shader shader = Shader.Find("Universal Render Pipeline/Lit");

			if (shader == null)
				shader = Shader.Find("Standard");

			var palette = new Material[prefabVariantCount];

			for (int i = 0; i < palette.Length; i++)
			{
				float hue = (float)i / palette.Length;

				Color color = Color.HSVToRGB(hue, 0.55f, 0.9f);

				var material = new Material(shader)
				{
					name = $"MonorailPalette_{i}",
					color = color,
				};

				palette[i] = material;
			}

			return palette;
		}

		private GameObject[] BuildPrefabVariants(Material[] palette)
		{
			var prefabs = new GameObject[palette.Length];

			for (int i = 0; i < prefabs.Length; i++)
			{
				GameObject root = new GameObject($"PrefabVariant_{i}");

				root.transform.SetParent(templateContainer, false);

				int towers = 1 + (i % towersPerCell);

				for (int t = 0; t < towers; t++)
				{
					GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cube);

					tower.name = $"Tower_{t}";

					Collider collider = tower.GetComponent<Collider>();

					if (collider != null)
					{
						if (Application.isPlaying)
							Destroy(collider);
						else
							DestroyImmediate(collider);
					}

					float height = maxTowerHeight * (0.35f + 0.65f * ((i + t) % 5) / 4f);

					float footprint = cellSize * 0.10f * (1f + (t % 2) * 0.5f);

					tower.transform.SetParent(root.transform, false);

					tower.transform.localPosition = new Vector3(
						(t - (towers - 1) * 0.5f) * footprint * 1.6f,
						height * 0.5f,
						((i % 2) - 0.5f) * footprint);

					tower.transform.localScale = new Vector3(footprint, height, footprint);

					Renderer renderer = tower.GetComponent<Renderer>();

					if (renderer != null)
						renderer.sharedMaterial = palette[i];
				}

				root.SetActive(false);

				prefabs[i] = root;
			}

			return prefabs;
		}

		private static void SetRegistryEntries(
			StreamingPrefabRegistry registry,
			List<StreamingPrefabRegistry.Entry> entries)
		{
			registry.SetEntries(entries.ToArray());
		}
	}
}
