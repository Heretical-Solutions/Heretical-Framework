using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;

using HereticalSolutions.AssetPipeline.Processing;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Deterministic city-scale level assembly for the world streaming
	/// monorail sample (stage 2: level/streaming). Produces every streamed
	/// placement — streets, avenues, house lots, park trees, the two
	/// multi-chunk landmarks — with keys bound to the baked mesh products'
	/// VFS guids, plus the monorail loop waypoints/stations and the slice
	/// settings the bake consumes.
	///
	/// <para>Layout grammar (city scale, 16 m chunks): a 32×32 chunk grid
	/// (512 m across, centered on the origin). Avenues run on every 4th
	/// chunk line and carve the grid into 4×4-chunk blocks; each block
	/// carries one street ring (roads are the sample's tileable 16 m
	/// segment) around a 2×2-chunk interior of house lots with park
	/// borders. The monorail loop runs above the avenues (waypoints every
	/// half-chunk, straight corners trimmed as quarter arcs). The landmark
	/// tower stands at the center road crossing (its podium spans 4
	/// chunks); the landmark bridge crosses the central east-west avenue
	/// over the central north-south avenue (spanning 3 chunks).</para>
	///
	/// <para>Everything is pure C# over <see cref="System.Numerics"/> so
	/// the same assembly drives both the Unity scene builder and the
	/// headless EditMode harness.</para>
	/// </summary>
	public static class MonorailLevelLayout
	{
		/// <summary>Chunks per grid side (32×32 = 1024 cells).</summary>
		public const int GridChunks = 32;

		/// <summary>Blocks per side (8×8 = 64 blocks of 4×4 chunks).</summary>
		public const int BlocksPerSide = GridChunks / 4;

		/// <summary>Chunks per block (avenue ring excluded).</summary>
		public const int BlockChunks = 4;

		/// <summary>House lots per block side (2×2 lots per block interior).</summary>
		public const int LotsPerBlockSide = 2;

		/// <summary>Deterministic scatter seed (placement content varies, never the grid).</summary>
		public const int Seed = 1337;

		/// <summary>Yaw steps are quarter turns — AABBs stay exact.</summary>
		public const int YawSteps = 4;

		/// <summary>Monorail beam elevation (waypoint Y).</summary>
		public const float BeamElevation = 8f;

		/// <summary>Monorail car speed in m/s along the loop.</summary>
		public const float CarSpeedMps = 12f;

		/// <summary>
		/// LOD band distances (world units), tuned to the layout scale: a
		/// full-detail band covering the avenue ring around the car
		/// (≈ 2.5 chunks of streets plus the block the car passes), a mid
		/// band reaching roughly halfway across a block cluster, and the far
		/// band for everything beyond. The HLOD pyramid consumes the same
		/// bands as level thresholds (L1 = 32 m tiles, L2 = 64 m tiles).
		/// </summary>
		public const float Lod0Distance = 48f;

		/// <summary>See <see cref="Lod0Distance"/>.</summary>
		public const float Lod1Distance = 144f;

		/// <summary>See <see cref="Lod0Distance"/>.</summary>
		public const float Lod2Distance = 288f;

		/// <summary>The two landmark placements, resolved by <see cref="Generate"/>.</summary>
		public const string TowerVariant = "landmark_tower";

		/// <summary>See <see cref="TowerVariant"/>.</summary>
		public const string BridgeVariant = "landmark_bridge";

		private static readonly string[] HouseVariants = { "house_a", "house_b", "house_c" };

		private static readonly string[] TreeVariants = { "tree_a", "tree_b" };

		/// <summary>
		/// Assembles the level: reads the mesh-product guids (from
		/// <paramref name="meshProductGuids"/> when given, else from the raw
		/// folder's <c>.assetmeta</c> sidecars), then walks the grammar.
		/// </summary>
		/// <param name="rawFolder">
		/// The sample's Assets/Raw folder holding the .fbx sources and their
		/// .assetmeta sidecars (source guids the bake derived the product
		/// guids from). May be null when <paramref name="meshProductGuids"/>
		/// is supplied (headless tests).
		/// </param>
		/// <param name="meshProductGuids">
		/// Optional pre-resolved guid per mesh product ("/house_a.lod0" →
		/// guid). Null resolves from the raw folder.
		/// </param>
		public static MonorailLevelPlan Generate(
			string rawFolder,
			IReadOnlyDictionary<string, Guid> meshProductGuids)
		{
			Dictionary<string, Guid> guids =
				meshProductGuids != null
					? new Dictionary<string, Guid>(meshProductGuids, StringComparer.Ordinal)
					: ReadMeshProductGuids(rawFolder);

			var placements = new List<MonorailPlacement>(1024);
			var rng = new Random(Seed);

			float chunk = MonorailAssetCatalog.ChunkSizeMeters;

			// World spans [-256, +256] on both axes; the grid's chunk lines
			// are at multiples of 16. Avenues sit on every 4th line, so the
			// west/south boundary lines (-256) are avenues too — the block
			// interiors tile the city face-adjacently.
			float halfWorld = GridChunks * chunk * 0.5f;

			// ---- landmark anchors (fixed; part of the grammar) ----

			// Tower at the central road crossing: chunks [12,16) × [12,16)
			// (x,z in world units [-64, 0) — its 14 m podium at y [0, 2]
			// and 30 m shaft clear four chunks; the placement spans the
			// chunk lines at -32 in both axes, so it covers ≥ 2 chunks on
			// each axis.
			Vector3 towerCenter = new Vector3(-32f, 0f, -32f);

			// Bridge across the central east-west avenue (z = 0) over the
			// central north-south avenue (x = 0): the 48 m arch spans
			// x ∈ [-24, +24] at z = 0 — three 16 m chunks end to end,
			// centered on the crossing so the monorail passes under it.
			Vector3 bridgeCenter = new Vector3(0f, 0f, 0f);

			HashSet<long> reservedChunks = new HashSet<long>();

			ReserveChunkRange(reservedChunks, towerCenter, 24f);   // 3×3 chunks around the tower podium
			ReserveChunkRange(reservedChunks, bridgeCenter, 32f);  // 4×2 chunks around the bridge span

			// ---- streets: every chunk line inside a block (the non-avenue
			// lines) carries one tileable road segment per chunk, forming a
			// ring around the block interior ----

			for (int blockX = 0; blockX < BlocksPerSide; blockX++)
			{
				for (int blockZ = 0; blockZ < BlocksPerSide; blockZ++)
				{
					// Chunk lines of this block, world units: the block's
					// west/south edge is the avenue line (block * 64 - 256),
					// its interior spans the next three chunk widths.
					float blockMinX = blockX * BlockChunks * chunk - halfWorld;
					float blockMinZ = blockZ * BlockChunks * chunk - halfWorld;

					EmitStreetRing(
						placements,
						guids,
						blockMinX,
						blockMinZ,
						chunk,
						// Boundary blocks share their outer edge with the
						// boundary avenue (which is placed on the inside of
						// the world line) — skip the duplicate ring edge.
						skipWest: blockX == 0,
						skipEast: blockX == BlocksPerSide - 1,
						skipSouth: blockZ == 0,
						skipNorth: blockZ == BlocksPerSide - 1,
						rng: rng);

					EmitBlockInterior(
						placements,
						guids,
						reservedChunks,
						blockMinX,
						blockMinZ,
						chunk,
						rng);
				}
			}

			// ---- avenues: the road segments on every 4th chunk line ----

			EmitAvenues(placements, guids, halfWorld, chunk, reservedChunks, rng);

			// ---- landmarks ----

			AddPlacement(
				placements,
				guids,
				TowerVariant,
				2, // far band: the tower reads from across the city
				towerCenter,
				0f,
				rng);

			AddPlacement(
				placements,
				guids,
				BridgeVariant,
				2,
				bridgeCenter,
				0f,
				rng);

			// ---- monorail loop: above the avenues, rounded corners ----

			Vector3[] waypoints = BuildLoopWaypoints(halfWorld, chunk);

			var stations = new[]
			{
				// One station per side, at the mid-side waypoint, 4 s dwell.
				new MonorailStation(0 * (waypoints.Length / 4), 4f),
				new MonorailStation(1 * (waypoints.Length / 4), 4f),
				new MonorailStation(2 * (waypoints.Length / 4), 4f),
				new MonorailStation(3 * (waypoints.Length / 4), 4f),
			};

			// ---- slice settings: the level-0 chunk grid ----

			var sliceSettings = new MonorailSliceSettings(
				chunk,
				new Vector3(-halfWorld, 0f, -halfWorld),
				"city",
				0.05f);

			return new MonorailLevelPlan(
				placements.ToArray(),
				waypoints,
				stations,
				in sliceSettings);
		}

		/// <summary>
		/// Resolves the mesh-product guid for one catalog variant + LOD
		/// from the raw folder's .assetmeta sidecars (source guid →
		/// <see cref="SubAssetGuid.Derive"/> of the product name).
		/// </summary>
		public static Guid ResolveMeshProductGuid(
			string rawFolder,
			string variant,
			int lodLevel)
		{
			string fileName = variant + ".lod" + lodLevel.ToString(CultureInfo.InvariantCulture) + ".fbx";

			string metaPath = Path.Combine(rawFolder, fileName + ".assetmeta");

			if (!File.Exists(metaPath))
			{
				throw new FileNotFoundException(
					"[MonorailLevelLayout] Missing .assetmeta for " + fileName
					+ " — run Heretical/Samples/World Streaming Monorail/Generate + Track + Bake first.",
					metaPath);
			}

			string json = File.ReadAllText(metaPath);

			Guid sourceGuid = ParseMetaGuid(json, metaPath);

			return SubAssetGuid.Derive(
				sourceGuid,
				variant + ".lod" + lodLevel.ToString(CultureInfo.InvariantCulture));
		}

		// ================================================================
		// Grammar internals
		// ================================================================

		private static void EmitStreetRing(
			List<MonorailPlacement> placements,
			Dictionary<string, Guid> guids,
			float blockMinX,
			float blockMinZ,
			float chunk,
			bool skipWest,
			bool skipEast,
			bool skipSouth,
			bool skipNorth,
			Random rng)
		{
			// The street ring hugs the block boundary: north + south edges
			// carry east-west segments (yaw 90), west + east edges carry
			// north-south segments (yaw 0). Corner chunks belong to the
			// north/south runs so the ring has no overlaps. Boundary blocks
			// skip the edge shared with the boundary avenue.
			for (int i = 0; i < BlockChunks; i++)
			{
				float x = blockMinX + i * chunk + chunk * 0.5f;

				// South edge (z = blockMinZ + 8).
				if (!skipSouth)
				{
					AddPlacement(
						placements, guids, "road_segment", 0,
						new Vector3(x, 0f, blockMinZ + chunk * 0.5f),
						90f, rng);
				}

				// North edge.
				if (!skipNorth)
				{
					AddPlacement(
						placements, guids, "road_segment", 0,
						new Vector3(x, 0f, blockMinZ + (BlockChunks - 1) * chunk + chunk * 0.5f),
						90f, rng);
				}
			}

			for (int i = 1; i < BlockChunks - 1; i++)
			{
				float z = blockMinZ + i * chunk + chunk * 0.5f;

				// West edge.
				if (!skipWest)
				{
					AddPlacement(
						placements, guids, "road_segment", 0,
						new Vector3(blockMinX + chunk * 0.5f, 0f, z),
						0f, rng);
				}

				// East edge.
				if (!skipEast)
				{
					AddPlacement(
						placements, guids, "road_segment", 0,
						new Vector3(blockMinX + (BlockChunks - 1) * chunk + chunk * 0.5f, 0f, z),
						0f, rng);
				}
			}
		}

		private static void EmitBlockInterior(
			List<MonorailPlacement> placements,
			Dictionary<string, Guid> guids,
			HashSet<long> reservedChunks,
			float blockMinX,
			float blockMinZ,
			float chunk,
			Random rng)
		{
			// The interior is the 2×2 chunk lot grid at the block center
			// (chunks 1..2 of the block on each axis). Houses sit one per
			// lot; trees fill the park border (the chunk ring around the
			// lots that the street ring does not occupy — none here, the
			// block is exactly streets + lots; the trees instead scatter
			// INSIDE the lots, beside each house).
			for (int lotX = 0; lotX < LotsPerBlockSide; lotX++)
			{
				for (int lotZ = 0; lotZ < LotsPerBlockSide; lotZ++)
				{
					float lotCenterX = blockMinX + (1 + lotX) * chunk + chunk * 0.5f;
					float lotCenterZ = blockMinZ + (1 + lotZ) * chunk + chunk * 0.5f;

					if (reservedChunks.Contains(ChunkKey(lotCenterX, lotCenterZ, chunk)))
						continue;

					string house = HouseVariants[rng.Next(HouseVariants.Length)];

					int yaw = rng.Next(YawSteps) * 90;

					AddPlacement(
						placements, guids, house, 0,
						new Vector3(lotCenterX, 0f, lotCenterZ),
						yaw, rng);

					// One tree per lot, at the lot's corner quadrant.
					string tree = TreeVariants[rng.Next(TreeVariants.Length)];

					float treeOffsetX = (rng.Next(2) * 2 - 1) * chunk * 0.25f;
					float treeOffsetZ = (rng.Next(2) * 2 - 1) * chunk * 0.25f;

					AddPlacement(
						placements, guids, tree, 0,
						new Vector3(lotCenterX + treeOffsetX, 0f, lotCenterZ + treeOffsetZ),
						rng.Next(YawSteps) * 90, rng);
				}
			}
		}

		private static void EmitAvenues(
			List<MonorailPlacement> placements,
			Dictionary<string, Guid> guids,
			float halfWorld,
			float chunk,
			HashSet<long> reservedChunks,
			Random rng)
		{
			// Avenues run on every 4th chunk line: the block boundary lines
			// (multiples of 64, offset by -256). North-south avenues at
			// x = -256 + k*64; east-west avenues likewise. Each avenue is a
			// run of tileable road segments, skipping chunks reserved by
			// landmarks (the tower crossing keeps its segments: the podium
			// is raised 2 m above the road surface, so the road passes
			// through underneath — the AABB overlap is intentional).
			for (int avenue = 0; avenue <= BlocksPerSide; avenue++)
			{
				float line = avenue * BlockChunks * chunk - halfWorld;

				// The boundary avenue on the far side (+halfWorld) places its
				// segments on the INSIDE of the line — the chunk beyond the
				// world edge does not exist.
				float center = line + chunk * 0.5f;

				if (center >= halfWorld)
					center = line - chunk * 0.5f;

				for (int i = 0; i < GridChunks; i++)
				{
					float along = i * chunk - halfWorld + chunk * 0.5f;

					// North-south avenue (yaw 0: the segment's length runs along Z).
					if (!reservedChunks.Contains(ChunkKey(center, along, chunk)))
					{
						AddPlacement(
							placements, guids, "road_segment", 0,
							new Vector3(center, 0f, along),
							0f, rng);
					}

					// East-west avenue (yaw 90).
					if (!reservedChunks.Contains(ChunkKey(along, center, chunk)))
					{
						AddPlacement(
							placements, guids, "road_segment", 0,
							new Vector3(along, 0f, center),
							90f, rng);
					}
				}
			}
		}

		/// <summary>
		/// The monorail loop: a rounded rectangle above the avenues, inset
		/// one chunk from the world boundary. Waypoints every half chunk;
		/// corners are quarter arcs of one-chunk radius (three waypoints
		/// per corner, replacing the sharp corner point).
		/// </summary>
		private static Vector3[] BuildLoopWaypoints(float halfWorld, float chunk)
		{
			// Loop rectangle: inset one chunk from the boundary so it runs
			// above the outermost avenue ring.
			float min = -halfWorld + chunk;
			float max = halfWorld - chunk;

			var waypoints = new List<Vector3>(4 * 2 * GridChunks);

			// Corner arc radius: one chunk.
			float r = chunk;

			// Straight runs: west (min,·) northward, north (·,max) eastward,
			// east (max,·) southward, south (·,min) westward.
			EmitStraight(waypoints, new Vector3(min + r, BeamElevation, min), new Vector3(max - r, BeamElevation, min), chunk * 0.5f);
			EmitArc(waypoints, new Vector3(max - r, BeamElevation, min + r), r, -90f, 0f);
			EmitStraight(waypoints, new Vector3(max, BeamElevation, min + r), new Vector3(max, BeamElevation, max - r), chunk * 0.5f);
			EmitArc(waypoints, new Vector3(max - r, BeamElevation, max - r), r, 0f, 90f);
			EmitStraight(waypoints, new Vector3(max - r, BeamElevation, max), new Vector3(min + r, BeamElevation, max), chunk * 0.5f);
			EmitArc(waypoints, new Vector3(min + r, BeamElevation, max - r), r, 90f, 180f);
			EmitStraight(waypoints, new Vector3(min, BeamElevation, max - r), new Vector3(min, BeamElevation, min + r), chunk * 0.5f);
			EmitArc(waypoints, new Vector3(min + r, BeamElevation, min + r), r, 180f, 270f);

			return waypoints.ToArray();
		}

		private static void EmitStraight(
			List<Vector3> waypoints,
			Vector3 from,
			Vector3 to,
			float step)
		{
			Vector3 delta = to - from;

			float length = delta.Length();

			int count = Math.Max(1, (int)(length / step + 0.5f));

			for (int i = 0; i < count; i++)
				waypoints.Add(from + delta * ((float)i / count));
		}

		private static void EmitArc(
			List<Vector3> waypoints,
			Vector3 center,
			float radius,
			float fromDegrees,
			float toDegrees)
		{
			// Three waypoints per quarter arc (excluding the start, which
			// the preceding straight emitted).
			for (int i = 1; i <= 3; i++)
			{
				float degrees = fromDegrees + (toDegrees - fromDegrees) * (i / 3f);

				float radians = degrees * ((float)Math.PI / 180f);

				waypoints.Add(new Vector3(
					center.X + radius * (float)Math.Cos(radians),
					center.Y,
					center.Z + radius * (float)Math.Sin(radians)));
			}
		}

		// ================================================================
		// Placement emission
		// ================================================================

		private static void AddPlacement(
			List<MonorailPlacement> placements,
			Dictionary<string, Guid> guids,
			string variant,
			int lodLevel,
			Vector3 center,
			float yawDegrees,
			Random rng)
		{
			string productName = variant + ".lod" + lodLevel.ToString(CultureInfo.InvariantCulture);

			Guid guid;

			if (!guids.TryGetValue("/" + productName, out guid))
			{
				// Fall back to deriving from the raw folder sidecar.
				throw new ArgumentException(
					"[MonorailLevelLayout] No guid for mesh product /" + productName
					+ " — pass the resolved product guids or a raw folder with .assetmeta sidecars.");
			}

			ProceduralMesh mesh = MonorailAssetCatalog.BuildLods(
				FindSpec(variant))[lodLevel];

			AABB3 worldBounds = ComputeWorldBounds(mesh, center, yawDegrees);

			placements.Add(new MonorailPlacement(
				variant,
				lodLevel,
				guid.ToString("D"),
				in worldBounds,
				yawDegrees));
		}

		/// <summary>
		/// The world AABB of one placement: the mesh vertices rotated by the
		/// yaw (quarter turns — the AABB is exact) and translated to
		/// <paramref name="center"/>, with the layout's Z-negation applied
		/// (symmetric, so the box is the same in both conventions).
		/// </summary>
		public static AABB3 ComputeWorldBounds(
			ProceduralMesh mesh,
			Vector3 center,
			float yawDegrees)
		{
			Vector3[] vertices = mesh.ToVertexArray();

			float radians = yawDegrees * ((float)Math.PI / 180f);

			float cos = (float)Math.Cos(radians);
			float sin = (float)Math.Sin(radians);

			// Quarter turns only: snap the trig to exact integers.
			cos = Math.Abs(cos) < 1e-6f ? 0f : (cos > 0f ? 1f : -1f);
			sin = Math.Abs(sin) < 1e-6f ? 0f : (sin > 0f ? 1f : -1f);

			float minX = float.MaxValue, maxX = float.MinValue;
			float minY = float.MaxValue, maxY = float.MinValue;
			float minZ = float.MaxValue, maxZ = float.MinValue;

			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 v = vertices[i];

				// Rotate around Y, negate Z (layout convention), translate.
				float x = v.X * cos - (-v.Z) * sin;
				float z = v.X * sin + (-v.Z) * cos;

				float worldX = center.X + x;
				float worldY = center.Y + v.Y;
				float worldZ = center.Z + z;

				if (worldX < minX) minX = worldX;
				if (worldX > maxX) maxX = worldX;
				if (worldY < minY) minY = worldY;
				if (worldY > maxY) maxY = worldY;
				if (worldZ < minZ) minZ = worldZ;
				if (worldZ > maxZ) maxZ = worldZ;
			}

			return new AABB3(
				new Vector3(minX, minY, minZ),
				new Vector3(maxX, maxY, maxZ));
		}

		/// <summary>
		/// The deterministic slice assignment of one placement: the set of
		/// grid chunk keys its world AABB intersects (inclusive — a
		/// placement touching a chunk line belongs to both neighbors, which
		/// is what makes the landmarks span multiple cells).
		/// </summary>
		public static List<string> ComputeChunkMembership(
			in AABB3 worldBounds,
			in MonorailSliceSettings sliceSettings)
		{
			var result = new List<string>(4);

			float chunk = sliceSettings.ChunkSize;

			int minX = (int)Math.Floor((worldBounds.Min.X - sliceSettings.Origin.X) / chunk);
			int minZ = (int)Math.Floor((worldBounds.Min.Z - sliceSettings.Origin.Z) / chunk);

			// Inclusive max: a bounds edge exactly ON a chunk line claims
			// both sides.
			int maxX = (int)Math.Floor((worldBounds.Max.X - sliceSettings.Origin.X - 1e-4f) / chunk);
			int maxZ = (int)Math.Floor((worldBounds.Max.Z - sliceSettings.Origin.Z - 1e-4f) / chunk);

			// Clamp to the grid.
			minX = Math.Max(0, Math.Min(GridChunks - 1, minX));
			maxX = Math.Max(0, Math.Min(GridChunks - 1, maxX));
			minZ = Math.Max(0, Math.Min(GridChunks - 1, minZ));
			maxZ = Math.Max(0, Math.Min(GridChunks - 1, maxZ));

			for (int x = minX; x <= maxX; x++)
			{
				for (int z = minZ; z <= maxZ; z++)
				{
					result.Add(sliceSettings.FormatCellKey(0, x, z));
				}
			}

			return result;
		}

		private static long ChunkKey(float worldX, float worldZ, float chunk)
		{
			int cx = (int)Math.Floor((worldX + GridChunks * chunk * 0.5f) / chunk);
			int cz = (int)Math.Floor((worldZ + GridChunks * chunk * 0.5f) / chunk);

			return ((long)cx << 32) | (uint)cz;
		}

		private static void ReserveChunkRange(
			HashSet<long> reserved,
			Vector3 center,
			float halfExtent)
		{
			float chunk = MonorailAssetCatalog.ChunkSizeMeters;

			int minCX = (int)Math.Floor((center.X - halfExtent + GridChunks * chunk * 0.5f) / chunk);
			int maxCX = (int)Math.Floor((center.X + halfExtent + GridChunks * chunk * 0.5f) / chunk);
			int minCZ = (int)Math.Floor((center.Z - halfExtent + GridChunks * chunk * 0.5f) / chunk);
			int maxCZ = (int)Math.Floor((center.Z + halfExtent + GridChunks * chunk * 0.5f) / chunk);

			for (int cx = minCX; cx <= maxCX; cx++)
			{
				for (int cz = minCZ; cz <= maxCZ; cz++)
					reserved.Add(((long)cx << 32) | (uint)cz);
			}
		}

		private static MonorailAssetSpec FindSpec(string variant)
		{
			for (int i = 0; i < MonorailAssetCatalog.Assets.Length; i++)
			{
				if (string.Equals(MonorailAssetCatalog.Assets[i].Name, variant, StringComparison.Ordinal))
					return MonorailAssetCatalog.Assets[i];
			}

			throw new ArgumentException("Unknown catalog variant: " + variant);
		}

		/// <summary>
		/// Reads every mesh-product guid ("/&lt;variant&gt;.lod&lt;N&gt;" → guid)
		/// from the raw folder's .assetmeta sidecars. Public so the manifest
		/// baker and the runtime rig can resolve the SAME product keys the
		/// layout baked into the placements (cross-level LOD products
		/// included).
		/// </summary>
		public static Dictionary<string, Guid> ReadMeshProductGuids(string rawFolder)
		{
			if (string.IsNullOrEmpty(rawFolder) || !Directory.Exists(rawFolder))
			{
				throw new DirectoryNotFoundException(
					"[MonorailLevelLayout] Raw folder not found: " + (rawFolder ?? "<null>")
					+ " — run the sample's Generate + Track + Bake menu items first.");
			}

			var guids = new Dictionary<string, Guid>(StringComparer.Ordinal);

			for (int i = 0; i < MonorailAssetCatalog.Assets.Length; i++)
			{
				MonorailAssetSpec spec = MonorailAssetCatalog.Assets[i];

				for (int lod = 0; lod < MonorailAssetCatalog.LodCount; lod++)
				{
					string productName = spec.Name + ".lod" + lod.ToString(CultureInfo.InvariantCulture);

					guids["/" + productName] = ResolveMeshProductGuid(rawFolder, spec.Name, lod);
				}
			}

			return guids;
		}

		private static Guid ParseMetaGuid(string json, string metaPath)
		{
			// The .assetmeta is a small flat JSON document; the guid is the
			// "guid":"…" field (32 hex digits, no dashes).
			const string marker = "\"guid\":\"";

			int start = json.IndexOf(marker, StringComparison.Ordinal);

			if (start < 0)
				throw new FormatException("No guid field in " + metaPath);

			start += marker.Length;

			int end = json.IndexOf('"', start);

			if (end < 0)
				throw new FormatException("Unterminated guid field in " + metaPath);

			string hex = json.Substring(start, end - start);

			Guid guid;

			if (!Guid.TryParseExact(hex, "N", out guid))
				throw new FormatException("Malformed guid '" + hex + "' in " + metaPath);

			return guid;
		}
	}
}
