using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Shared fixture builders for the WorldStreaming test suite.
	/// </summary>
	public static class StreamingTestHelpers
	{
		/// <summary>Builder shortcut for a manifest built from descriptors.</summary>
		public static StreamingManifest Manifest(params StreamingCellDescriptor[] cells)
		{
			return new StreamingManifest(cells);
		}

		/// <summary>
		/// A LOD-0 cell centered at <paramref name="center"/> with one
		/// geometry asset named after the cell.
		/// </summary>
		public static StreamingCellDescriptor Cell(
			int ordinal,
			Vector3 center,
			float halfExtent,
			long bytes = 1024,
			StreamingCellFlags flags = StreamingCellFlags.None,
			StreamingAssetEntry[] assets = null)
		{
			return new StreamingCellDescriptor
			{
				Id = new StreamingCellId(ordinal, $"cell_{ordinal}"),
				ParentId = StreamingCellId.Null,
				LodLevel = 0,
				Bounds = AABB3.FromCenterRadius(center, halfExtent),
				ScreenErrorMetric = 1f,
				EstimatedBytes = bytes,
				Assets = assets ?? new[]
				{
					new StreamingAssetEntry(
						$"geom_{ordinal}",
						"geometry",
						StreamingAssetRole.Geometry,
						bytes,
						AABB3.FromCenterRadius(center, halfExtent)),
				},
				Flags = flags,
			};
		}

		/// <summary>
		/// A cell whose asset list is exactly <paramref name="assets"/>
		/// (multi-cell asset fixtures).
		/// </summary>
		public static StreamingCellDescriptor CellWithAssets(
			int ordinal,
			Vector3 center,
			float halfExtent,
			long bytes,
			StreamingAssetEntry[] assets)
		{
			return Cell(ordinal, center, halfExtent, bytes, StreamingCellFlags.None, assets);
		}

		/// <summary>
		/// An asset entry with its true world bounds (multi-cell/rotated
		/// fixtures).
		/// </summary>
		public static StreamingAssetEntry Asset(
			string key,
			long bytes,
			in AABB3 worldBounds)
		{
			return new StreamingAssetEntry(
				key,
				"geometry",
				StreamingAssetRole.Geometry,
				bytes,
				in worldBounds);
		}

		/// <summary>
		/// A radius-shell anchor at <paramref name="position"/>.
		/// </summary>
		public static PositionStreamingAnchor RadiusAnchor(
			int id,
			Vector3 position,
			float loadRadius,
			float unloadRadius)
		{
			var volume = new RadiusShellStreamingVolume(position, loadRadius);

			return new PositionStreamingAnchor(
				id,
				position,
				volume,
				loadRadius,
				unloadRadius);
		}

		/// <summary>
		/// A radius-less anchor with no volume (pure distance hysteresis
		/// fixtures).
		/// </summary>
		public static PositionStreamingAnchor BareAnchor(
			int id,
			Vector3 position,
			float loadRadius,
			float unloadRadius)
		{
			return new PositionStreamingAnchor(id, position, null, loadRadius, unloadRadius);
		}

		/// <summary>
		/// A perspective view-projection matrix looking down +Z.
		/// </summary>
		public static Matrix4x4 LookForwardVP(
			Vector3 eye,
			float fovDegrees = 90f,
			float near = 1f,
			float far = 100f)
		{
			Matrix4x4 view = Matrix4x4.CreateLookAt(
				eye,
				eye + Vector3.UnitZ,
				Vector3.UnitY);

			Matrix4x4 proj = Matrix4x4.CreatePerspectiveFieldOfView(
				fovDegrees * (MathF.PI / 180f),
				1f,
				near,
				far);

			return view * proj;
		}

		/// <summary>Mutable fake frustum view for live-pull volume tests.</summary>
		public sealed class FakeFrustumView : IFrustumView
		{
			public Matrix4x4 Matrix;

			public long MutableVersion;

			public Matrix4x4 ViewProjectionMatrix => Matrix;

			public EClipSpaceConvention Convention => EClipSpaceConvention.Direct3D;

			public long Version => MutableVersion;
		}

		/// <summary>Deterministic pass clock for ms-budget tests.</summary>
		public sealed class FakePassClock : StreamingScheduler.IPassClock
		{
			private double elapsed;

			public void Restart() => elapsed = 0;

			public double ElapsedMilliseconds => elapsed;

			public void Advance(double ms) => elapsed += ms;
		}

		/// <summary>
		/// Builds a scheduler + fakes over a manifest. The pass clock always
		/// defaults to a deterministic fake — wall-clock passes would make
		/// residency depend on machine speed (JIT noise trips the ms budget
		/// on cold passes), violating the determinism criterion.
		/// </summary>
		public static StreamingScheduler Scheduler(
			StreamingManifest manifest,
			out FakeCellContentLoader loader,
			out FakeAssetInstanceAdapter adapter,
			out StreamingEvents events,
			StreamingBudgets budgets = null,
			FakePassClock clock = null,
			long evictionGracePasses = 2)
		{
			loader = new FakeCellContentLoader();

			adapter = new FakeAssetInstanceAdapter();

			events = new StreamingEvents();

			return new StreamingScheduler(
				manifest,
				loader,
				adapter,
				null,
				null,
				null,
				budgets ?? new StreamingBudgets(),
				events,
				clock ?? new FakePassClock(),
				evictionGracePasses);
		}

		/// <summary>
		/// Runs one full pass over the anchors.
		/// </summary>
		public static void Pass(
			StreamingScheduler scheduler,
			StreamingManifest manifest,
			DesiredSetComputer computer,
			DesiredSetResult output,
			params IStreamingAnchor[] anchors)
		{
			scheduler.Process(
				anchors,
				new ZeroWorldOffsetProvider(),
				null,
				computer,
				output);
		}

		/// <summary>
		/// A hierarchical streaming cell with an explicit parent link
		/// (HLOD fixtures).
		/// </summary>
		public static StreamingCellDescriptor HierarchicalCell(
			int ordinal,
			StreamingCellId parent,
			int lodLevel,
			Vector3 center,
			float halfExtent,
			float screenError = 1f,
			long bytes = 1024,
			StreamingCellFlags flags = StreamingCellFlags.None)
		{
			return new StreamingCellDescriptor
			{
				Id = new StreamingCellId(ordinal, $"cell_{ordinal}"),
				ParentId = parent,
				LodLevel = lodLevel,
				Bounds = AABB3.FromCenterRadius(center, halfExtent),
				ScreenErrorMetric = screenError,
				EstimatedBytes = bytes,
				Assets = new[]
				{
					new StreamingAssetEntry(
						$"geom_{ordinal}",
						"geometry",
						StreamingAssetRole.Geometry,
						bytes,
						AABB3.FromCenterRadius(center, halfExtent)),
				},
				Flags = flags,
			};
		}

		/// <summary>
		/// 4×2 hierarchical world (Stage 5 fixtures): 8 level-0 cells
		/// (c0..c7) arranged along +X, merged in pairs into level-1 parents
		/// (p0..p3), merged again into level-2 grands (g0..g1), all under
		/// the level-3 root. Cell size 2×2, so cell ci spans
		/// x ∈ [2i, 2i+2]; parent p_j covers children 2j/2j+1;
		/// grand g_k covers parents 2k/2k+1. The world spans x ∈ [0, 16].
		/// Ordinals: 1..8 leaves, 11..14 parents, 21..22 grands, 31 root.
		/// </summary>
		public static StreamingManifest HierarchicalWorld(long bytes = 64)
		{
			var cells = new StreamingCellDescriptor[16];

			for (int i = 0; i < 8; i++)
			{
				cells[i] = HierarchicalCell(
					1 + i,
					new StreamingCellId(11 + (i >> 1)),
					0,
					new Vector3(2f * i + 1f, 0f, 0f),
					1f,
					1f,
					bytes);
			}

			for (int j = 0; j < 4; j++)
			{
				cells[8 + j] = HierarchicalCell(
					11 + j,
					new StreamingCellId(21 + (j >> 1)),
					1,
					new Vector3(4f * j + 2f, 0f, 0f),
					2f,
					2f,
					bytes);
			}

			for (int k = 0; k < 2; k++)
			{
				cells[12 + k] = HierarchicalCell(
					21 + k,
					new StreamingCellId(31),
					2,
					new Vector3(8f * k + 4f, 0f, 0f),
					4f,
					4f,
					bytes);
			}

			cells[14] = HierarchicalCell(
				31,
				StreamingCellId.Null,
				3,
				new Vector3(8f, 0f, 0f),
				8f,
				8f,
				bytes);

			cells[15] = HierarchicalCell(
				32,
				StreamingCellId.Null,
				3,
				new Vector3(1000f, 0f, 0f),
				8f,
				8f,
				bytes);

			return new StreamingManifest(cells);
		}

		/// <summary>
		/// Scheduler + HLOD controller over a hierarchical manifest.
		/// Anchor positions land in manifest space via the zero offset
		/// provider, so view positions equal anchor positions.
		/// </summary>
		public static StreamingScheduler HlodScheduler(
			StreamingManifest manifest,
			HlodPyramid pyramid,
			out FakeCellContentLoader loader,
			out FakeAssetInstanceAdapter adapter,
			out StreamingEvents events,
			ILodMetric metric,
			HlodTransitionMode mode = HlodTransitionMode.ChildrenFirst,
			float hysteresis = 0.1f,
			StreamingBudgets budgets = null,
			long evictionGracePasses = 2)
		{
			loader = new FakeCellContentLoader();

			adapter = new FakeAssetInstanceAdapter();

			events = new StreamingEvents();

			var controller = new HlodController(
				pyramid,
				metric,
				mode,
				hysteresis);

			return new StreamingScheduler(
				manifest,
				loader,
				adapter,
				null,
				null,
				null,
				budgets ?? new StreamingBudgets(),
				events,
				new FakePassClock(),
				evictionGracePasses,
				controller);
		}
	}
}
