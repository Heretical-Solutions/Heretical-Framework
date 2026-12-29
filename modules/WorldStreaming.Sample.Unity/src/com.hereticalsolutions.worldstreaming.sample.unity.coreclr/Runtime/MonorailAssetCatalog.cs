using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// One logical asset of the monorail city: a stable name, the bake
	/// category (which archive it lands in), and the per-LOD builder.
	/// </summary>
	public sealed class MonorailAssetSpec
	{
		/// <summary>Creates the spec.</summary>
		public MonorailAssetSpec(
			string name,
			string category,
			Func<int, ProceduralMesh> build)
		{
			Name = name;
			Category = category;
			Build = build;
		}

		/// <summary>Stable asset name (file base name and product name prefix).</summary>
		public string Name { get; }

		/// <summary>Bake category: houses / trees / roads / landmarks / monorail.</summary>
		public string Category { get; }

		/// <summary>Builds the triangle-soup mesh for the given LOD level (0..2).</summary>
		public Func<int, ProceduralMesh> Build { get; }
	}

	/// <summary>
	/// The deterministic asset catalog of the world streaming monorail sample:
	/// 3 house variants, 2 tree variants, 1 road segment, 1 monorail car and 2
	/// landmarks that deliberately exceed the 16 m chunk size.
	///
	/// <para>Every asset is generated at 3 LOD levels. The per-LOD palette
	/// shift (<see cref="ApplyLodTint"/>) makes LOD transitions visually
	/// obvious: LOD1 darkens and cools, LOD2 darkens further and warms.</para>
	/// </summary>
	public static class MonorailAssetCatalog
	{
		/// <summary>Number of LOD levels generated per asset.</summary>
		public const int LodCount = 3;

		/// <summary>The streaming chunk size the landmarks deliberately exceed.</summary>
		public const float ChunkSizeMeters = 16f;

		/// <summary>All assets, in deterministic order.</summary>
		public static readonly MonorailAssetSpec[] Assets =
		{
			new MonorailAssetSpec("house_a", "houses", MonorailAssetBuilders.BuildHouseA),
			new MonorailAssetSpec("house_b", "houses", MonorailAssetBuilders.BuildHouseB),
			new MonorailAssetSpec("house_c", "houses", MonorailAssetBuilders.BuildHouseC),
			new MonorailAssetSpec("tree_a", "trees", MonorailAssetBuilders.BuildTreeA),
			new MonorailAssetSpec("tree_b", "trees", MonorailAssetBuilders.BuildTreeB),
			new MonorailAssetSpec("road_segment", "roads", MonorailAssetBuilders.BuildRoadSegment),
			new MonorailAssetSpec("monorail_car", "monorail", MonorailLandmarkBuilders.BuildMonorailCar),
			new MonorailAssetSpec("landmark_tower", "landmarks", MonorailLandmarkBuilders.BuildLandmarkTower),
			new MonorailAssetSpec("landmark_bridge", "landmarks", MonorailLandmarkBuilders.BuildLandmarkBridge),
		};

		/// <summary>All bake categories, in deterministic order.</summary>
		public static readonly string[] Categories =
		{
			"houses",
			"trees",
			"roads",
			"landmarks",
			"monorail",
		};

		/// <summary>
		/// Builds the LOD levels of <paramref name="spec"/>, applying the
		/// per-LOD palette shift so LOD transitions are visually obvious.
		/// LOD0 keeps the authored colors exactly.
		/// </summary>
		public static ProceduralMesh[] BuildLods(MonorailAssetSpec spec)
		{
			var result = new ProceduralMesh[LodCount];

			for (int lod = 0; lod < LodCount; lod++)
			{
				result[lod] = spec.Build(lod);

				if (lod > 0)
					ApplyLodTint(result[lod], lod);
			}

			return result;
		}

		/// <summary>
		/// Recolors a mesh in place for a LOD level. Level 1 darkens toward a
		/// cooler tone; level 2 darkens further with a warm shift — the
		/// combination is deliberately visible from a distance. Every triangle
		/// carries a single flat color, so shifting all three corners
		/// identically keeps faces flat.
		/// </summary>
		public static void ApplyLodTint(ProceduralMesh mesh, int lodLevel)
		{
			Vector4[] colors = mesh.ToColorArray();

			for (int i = 0; i < colors.Length; i++)
			{
				Vector4 c = colors[i];

				if (lodLevel == 1)
				{
					colors[i] = new Vector4(
						c.X * 0.72f,
						c.Y * 0.72f,
						Math.Min(1f, c.Z * 0.72f + 0.10f),
						1f);
				}
				else
				{
					colors[i] = new Vector4(
						Math.Min(1f, c.X * 0.50f + 0.08f),
						c.Y * 0.50f,
						c.Z * 0.50f,
						1f);
				}
			}

			mesh.ReplaceColors(colors);
		}
	}
}
