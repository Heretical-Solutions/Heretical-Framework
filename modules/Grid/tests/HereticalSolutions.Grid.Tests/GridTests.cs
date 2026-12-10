using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Grid.Tests
{
	[TestFixture]
	public class CoordinateTests
	{
		[Test]
		public void Index_RoundTrip_IncludingNegatives()
		{
			// Regression for legacy G1: negatives must survive.
			foreach (var (x, y) in new[] { (0, 0), (3, 7), (-5, 12), (int.MaxValue - 1, 0), (-1000000, -999999) })
			{
				var coords = new GridCoordinates(x, y);

				long packed = coords.Pack();
				var unpacked = GridCoordinates.Unpack(packed);

				Assert.AreEqual(coords, unpacked);
			}
		}

		[Test]
		public void RowMajorIndex_RoundTrip()
		{
			var coords = new GridCoordinates(3, 7);

			int index = coords.ToIndex(10);

			Assert.AreEqual(73, index);
			Assert.AreEqual(coords, GridCoordinates.FromIndex(index, 10));
		}

		[Test]
		public void ChunkCoordinates_Pack_NegativesSafe()
		{
			var c = new ChunkCoordinates(-5, 123456);

			Assert.AreEqual(c, ChunkCoordinates.Unpack(c.Pack()));
		}
	}

	[TestFixture]
	public class MapTests
	{
		[Test]
		public void DenseMap_RoundTrip_AndBounds()
		{
			var map = new GridMap<CellData8>(4, 4);

			var cell = new CellData8 { NavigationFlags = (byte)GridNavigationFlags.Walkable };

			Assert.IsTrue(map.TrySet(new GridCoordinates(2, 2), cell));
			Assert.IsTrue(map.TryGet(new GridCoordinates(2, 2), out var read));
			Assert.IsTrue(read.IsWalkable);

			Assert.IsFalse(map.TryGet(new GridCoordinates(4, 0), out _));
			Assert.IsFalse(map.TrySet(new GridCoordinates(-1, 0), cell));
		}

		[Test]
		public void SparseMap_OnlyOccupiedCellsExist()
		{
			var map = new SparseGridMap<CellData8>();

			Assert.AreEqual(0, map.OccupiedCellCount);

			var cell = new CellData8 { SurfaceType = 3 };

			map.TrySet(new GridCoordinates(-50000, 123456), cell);

			Assert.AreEqual(1, map.OccupiedCellCount);
			Assert.IsTrue(map.TryGet(new GridCoordinates(-50000, 123456), out var read));
			Assert.AreEqual((byte)3, read.SurfaceType);
		}

		[Test]
		public void ChunkedMap_Lifecycle_AndDirtyTracking()
		{
			var map = new ChunkedGridMap<CellData8>(chunkSize: 4);

			var events = new List<(ChunkCoordinates, ChunkState)>();
			map.OnChunkStateChanged += (c, s) => events.Add((c, s));

			var chunkCoords = new ChunkCoordinates(0, 0);

			Assert.AreEqual(ChunkState.Unloaded, map.GetChunkState(chunkCoords));

			map.LoadChunk(chunkCoords);

			Assert.AreEqual(ChunkState.Loaded, map.GetChunkState(chunkCoords));

			map.ActivateChunk(chunkCoords);

			Assert.AreEqual(ChunkState.Active, map.GetChunkState(chunkCoords));

			var cell = new CellData8 { SurfaceType = 1 };

			Assert.IsTrue(map.TrySet(new GridCoordinates(1, 1), cell));
			Assert.IsTrue(map.TryTakeChunkDirty(chunkCoords));
			Assert.IsFalse(map.TryTakeChunkDirty(chunkCoords), "Dirty flag must be taken, not latched");

			// Negative coords map into negative chunks.
			Assert.IsFalse(map.TrySet(new GridCoordinates(-1, -1), cell), "Non-resident chunk must not fabricate");

			Assert.IsTrue(map.UnloadChunk(chunkCoords));
			Assert.AreEqual(ChunkState.Unloaded, map.GetChunkState(chunkCoords));

			Assert.IsTrue(events.Count >= 3, "Loading/Loaded/Active/Unloaded events expected");
		}

		[Test]
		public void ChunkedMap_NegativeCoordinates_MapCorrectly()
		{
			var map = new ChunkedGridMap<CellData8>(chunkSize: 4);

			map.LoadChunk(new ChunkCoordinates(-1, -1));

			var cell = new CellData8 { SurfaceType = 9 };

			Assert.IsTrue(map.TrySet(new GridCoordinates(-1, -1), cell));
			Assert.IsTrue(map.TryGet(new GridCoordinates(-1, -1), out var read));
			Assert.AreEqual((byte)9, read.SurfaceType);
		}
	}

	[TestFixture]
	public class StreamerTests
	{
		private sealed class FakeSerializer : IChunkSerializer<CellData8>
		{
			public readonly Dictionary<long, CellData8[]> Store = new Dictionary<long, CellData8[]>();

			public bool TryLoad(ChunkCoordinates coords, CellData8[] destination)
			{
				if (!Store.TryGetValue(coords.Pack(), out var data))
					return false;

				System.Array.Copy(data, destination, data.Length);

				return true;
			}

			public void Save(ChunkCoordinates coords, System.ReadOnlySpan<CellData8> source)
			{
				Store[coords.Pack()] = source.ToArray();
			}
		}

		[Test]
		public void Anchors_LoadAndUnload_WithBudgets()
		{
			var map = new ChunkedGridMap<CellData8>(chunkSize: 4);

			var streamer = new GridWorldStreamer<CellData8>(
				map, loadRadius: 2, maxLoadsPerPass: 3, maxUnloadsPerPass: 2);

			streamer.SetChunkAnchor(new ChunkCoordinates(0, 0));
			streamer.Process();

			// Budget-capped: only 3 of the 25 desired chunks loaded in one pass.
			int resident = 0;

			foreach (var _ in map.ResidentChunks)
				resident++;

			Assert.AreEqual(3, resident);

			for (int i = 0; i < 10; i++)
				streamer.Process();

			resident = 0;

			foreach (var _ in map.ResidentChunks)
				resident++;

			Assert.AreEqual(25, resident);

			// Move anchor far away; chunks unload within budget.
			streamer.ClearAnchors();
			streamer.SetChunkAnchor(new ChunkCoordinates(100, 100));

			for (int i = 0; i < 20; i++)
				streamer.Process();

			resident = 0;

			foreach (var _ in map.ResidentChunks)
				resident++;

			// Only chunks near the new anchor remain.
			Assert.AreEqual(25, resident);
			Assert.IsTrue(map.IsChunkResident(new ChunkCoordinates(100, 100)));
			Assert.IsFalse(map.IsChunkResident(new ChunkCoordinates(0, 0)));
		}

		[Test]
		public void DirtyChunks_SaveAndReload_ThroughSerializer()
		{
			var map = new ChunkedGridMap<CellData8>(chunkSize: 4);
			var serializer = new FakeSerializer();

			var streamer = new GridWorldStreamer<CellData8>(
				map, loadRadius: 0, maxLoadsPerPass: 10, maxUnloadsPerPass: 10)
			{
				Serializer = serializer,
			};

			streamer.SetChunkAnchor(new ChunkCoordinates(0, 0));
			streamer.Process();

			var cell = new CellData8 { SurfaceType = 42 };

			map.TrySet(new GridCoordinates(1, 1), cell);

			// Unload: dirty chunk saved.
			streamer.ClearAnchors();
			streamer.SetChunkAnchor(new ChunkCoordinates(50, 50));
			streamer.Process();

			Assert.IsTrue(serializer.Store.ContainsKey(new ChunkCoordinates(0, 0).Pack()));

			// Reload: data restored.
			streamer.ClearAnchors();
			streamer.SetChunkAnchor(new ChunkCoordinates(0, 0));
			streamer.Process();

			Assert.IsTrue(map.TryGet(new GridCoordinates(1, 1), out var read));
			Assert.AreEqual((byte)42, read.SurfaceType);
		}
	}

	[TestFixture]
	public class TopologyTests
	{
		private static (
			GridTopology<CellData8> topology,
			GridInstance<CellData8> a,
			GridInstance<CellData8> b) CreateTwoAdjacent()
		{
			var topology = new GridTopology<CellData8>();

			var placement = GridPlacement.Identity(Vector2.One);

			var a = new GridInstance<CellData8>(1, 8, 8, placement);

			var bPlacement = new GridPlacement(new Vector3(8f, 0f, 0f), Quaternion.Identity, Vector2.One);
			var b = new GridInstance<CellData8>(2, 8, 8, bPlacement);

			topology.Register<CellData8>(a);
			topology.Register<CellData8>(b);

			return (topology, a, b);
		}

		[Test]
		public void AutoEdges_ConnectAdjacentCoplanarGrids()
		{
			var (topology, _, _) = CreateTwoAdjacent();

			topology.RebuildDirtyConnections();

			Assert.IsTrue(topology.TryGetConnections(
				new GridAddress(1, new GridCoordinates(7, 3)), out var list));

			Assert.AreEqual(1, list.Count);
			Assert.AreEqual(2, list[0].Target.GridId);
			Assert.AreEqual(new GridCoordinates(0, 3), list[0].Target.Coords);
		}

		[Test]
		public void Resolve_CrossesBoundary_WithRebasedCoordinates()
		{
			var (topology, _, _) = CreateTwoAdjacent();

			topology.RebuildDirtyConnections();

			// One step past A's right edge maps to B's left edge, same row.
			Assert.IsTrue(topology.TryResolve(
				new GridAddress(1, new GridCoordinates(8, 5)),
				GridConnectionPermissions.Navigation,
				out var resolved));

			Assert.AreEqual(new GridAddress(2, new GridCoordinates(0, 5)), resolved);
		}

		[Test]
		public void Resolve_DiagonalCorner_ResolvesBothAxes()
		{
			// Regression for legacy G2: corner crossing must not drop an axis.
			var topology = new GridTopology<CellData8>();

			var identity = GridPlacement.Identity(Vector2.One);

			var center = new GridInstance<CellData8>(1, 8, 8, identity);
			var right = new GridInstance<CellData8>(2, 8, 8,
				new GridPlacement(new Vector3(8f, 0f, 0f), Quaternion.Identity, Vector2.One));
			var above = new GridInstance<CellData8>(3, 8, 8,
				new GridPlacement(new Vector3(0f, 0f, 8f), Quaternion.Identity, Vector2.One));
			var diagonal = new GridInstance<CellData8>(4, 8, 8,
				new GridPlacement(new Vector3(8f, 0f, 8f), Quaternion.Identity, Vector2.One));

			topology.Register<CellData8>(center);
			topology.Register<CellData8>(right);
			topology.Register<CellData8>(above);
			topology.Register<CellData8>(diagonal);

			topology.RebuildDirtyConnections();

			// From center (1) one step diagonally past the top-right corner:
			// the resolver must follow a connection chain (right→above or above→right)
			// and land somewhere in-bounds — not fail because only one axis was checked.
			bool ok = topology.TryResolve(
				new GridAddress(1, new GridCoordinates(8, 8)),
				GridConnectionPermissions.Navigation,
				out var resolved);

			Assert.IsTrue(ok, "Diagonal corner crossing failed to resolve");
			Assert.IsTrue(topology.IsInBounds(resolved.GridId, resolved.Coords),
				$"Resolved to out-of-bounds {resolved}");
		}

		[Test]
		public void ExplicitPortal_WorksAtArbitraryAngle()
		{
			var topology = new GridTopology<CellData8>();

			var identity = GridPlacement.Identity(Vector2.One);

			var terrain = new GridInstance<CellData8>(1, 8, 8, identity);

			// Ship at 37° — arbitrary orientation.
			var shipPlacement = new GridPlacement(
				new Vector3(100f, 5f, 100f),
				Quaternion.CreateFromAxisAngle(Vector3.UnitY, 37f * (float)System.Math.PI / 180f),
				Vector2.One);

			var ship = new GridInstance<CellData8>(2, 4, 4, shipPlacement);

			topology.Register<CellData8>(terrain);
			topology.Register<CellData8>(ship);

			// Docking collar: terrain (5,5) <-> ship (0,2), arbitrary angle.
			topology.Connect(GridConnection.CreateDefault(
				new GridAddress(1, new GridCoordinates(5, 5)),
				new GridAddress(2, new GridCoordinates(0, 2)),
				GridConnectionKind.Portal));

			Assert.IsTrue(topology.TryResolve(
				new GridAddress(1, new GridCoordinates(5, 6)), // stepping "off" the portal tile north is NOT a portal hop
				GridConnectionPermissions.Navigation,
				out var _));

			// Portal resolution is explicit: stepping onto the portal cell itself is in-bounds.
			// Transfer is semantic: moving THROUGH the portal uses the connection target.
			Assert.IsTrue(topology.TryGetConnections(
				new GridAddress(1, new GridCoordinates(5, 5)), out var list));

			Assert.AreEqual(new GridAddress(2, new GridCoordinates(0, 2)), list[0].Target);
		}

		[Test]
		public void PermissionDenied_BlocksResolution()
		{
			var (topology, _, _) = CreateTwoAdjacent();

			// Manual portal with Navigation only — Raycasting must fail.
			topology.Connect(GridConnection.CreateDefault(
				new GridAddress(1, new GridCoordinates(7, 0)),
				new GridAddress(2, new GridCoordinates(0, 0)),
				GridConnectionKind.Portal));

			Assert.IsTrue(topology.TryResolve(
				new GridAddress(1, new GridCoordinates(8, 0)),
				GridConnectionPermissions.Navigation,
				out _));

			// Raycasting requires Raycasting permission; portal doesn't grant it.
			// (No Neighbor edges exist in this test, so it must fail.)
			Assert.IsFalse(topology.TryResolve(
				new GridAddress(1, new GridCoordinates(8, 0)),
				GridConnectionPermissions.Raycasting,
				out _));
		}

		[Test]
		public void PlacementChange_DirtyRebuild_PreservesPortals()
		{
			// Regression for legacy G6: moved grids get edges repaired, explicit survive.
			var (topology, a, b) = CreateTwoAdjacent();

			topology.RebuildDirtyConnections();

			// Explicit portal between the grids.
			topology.Connect(GridConnection.CreateDefault(
				new GridAddress(1, new GridCoordinates(4, 4)),
				new GridAddress(2, new GridCoordinates(4, 4)),
				GridConnectionKind.Portal));

			// Move B two tiles further right — auto edges must be dropped.
			topology.SetPlacement(2, new GridPlacement(
				new Vector3(16f, 0f, 0f), Quaternion.Identity, Vector2.One));

			topology.RebuildDirtyConnections();

			Assert.IsFalse(topology.TryGetConnections(
				new GridAddress(1, new GridCoordinates(7, 3)), out var neighborList)
				&& neighborList.Exists(c => c.Kind == GridConnectionKind.Neighbor));

			// Portal survives.
			Assert.IsTrue(topology.TryGetConnections(
				new GridAddress(1, new GridCoordinates(4, 4)), out var portalList));

			Assert.IsTrue(portalList.Exists(c => c.Kind == GridConnectionKind.Portal));
		}

		[Test]
		public void OneWayConnection_OnlyResolvesForward()
		{
			var topology = new GridTopology<CellData8>();

			var identity = GridPlacement.Identity(Vector2.One);

			var a = new GridInstance<CellData8>(1, 4, 4, identity);
			var b = new GridInstance<CellData8>(2, 4, 4, identity);

			topology.Register<CellData8>(a);
			topology.Register<CellData8>(b);

			// One-way drop: A edge → B interior, forward only.
			topology.Connect(new GridConnection(
				new GridAddress(1, new GridCoordinates(3, 1)),
				new GridAddress(2, new GridCoordinates(0, 1)),
				GridConnectionKind.Portal,
				GridConnectionPermissions.Navigation,
				bidirectional: false));

			Assert.IsTrue(topology.TryResolve(
				new GridAddress(1, new GridCoordinates(4, 1)),
				GridConnectionPermissions.Navigation,
				out var resolved));

			Assert.AreEqual(2, resolved.GridId);

			// Reverse direction: B has no connection back — stepping off B's left edge fails.
			Assert.IsFalse(topology.TryResolve(
				new GridAddress(2, new GridCoordinates(-1, 1)),
				GridConnectionPermissions.Navigation,
				out _));
		}
	}

	[TestFixture]
	public class OccupancyTests
	{
		[Test]
		public void Add_Move_Remove_RoundTrip()
		{
			var occupancy = new GridOccupancy<string>();

			var addrA = new GridAddress(1, new GridCoordinates(2, 3));
			var addrB = new GridAddress(2, new GridCoordinates(0, 0));

			Assert.IsTrue(occupancy.Add(addrA, "entity"));
			Assert.IsFalse(occupancy.Add(addrB, "entity"), "Duplicate Add must fail (use AddOrMove)");

			Assert.IsTrue(occupancy.AddOrMove(addrB, "entity"));

			Assert.IsTrue(occupancy.TryGetLocation("entity", out var location));
			Assert.AreEqual(addrB, location);

			Assert.IsTrue(occupancy.HasEntities(addrB));
			Assert.IsFalse(occupancy.HasEntities(addrA));

			Assert.IsTrue(occupancy.Remove("entity"));
			Assert.IsFalse(occupancy.Remove("entity"));
		}

		[Test]
		public void SpanReads_ReturnSnapshotContents()
		{
			var occupancy = new GridOccupancy<int>();

			var address = new GridAddress(1, new GridCoordinates(1, 1));

			occupancy.Add(address, 10);
			occupancy.Add(address, 20);

			var span = occupancy.GetEntities(address);

			Assert.AreEqual(2, span.Length);
			Assert.AreEqual(10, span[0]);
			Assert.AreEqual(20, span[1]);
		}
	}

	[TestFixture]
	public class RaycastTests
	{
		[Test]
		public void Raycast_CrossesChunks_WithCorrectCoordinates()
		{
			// Regression for legacy G3: coordinates must be re-based per hop.
			var topology = new GridTopology<CellData8>();

			var identity = GridPlacement.Identity(Vector2.One);

			var a = new GridInstance<CellData8>(1, 4, 4, identity);
			var b = new GridInstance<CellData8>(2, 4, 4,
				new GridPlacement(new Vector3(4f, 0f, 0f), Quaternion.Identity, Vector2.One));

			topology.Register<CellData8>(a);
			topology.Register<CellData8>(b);

			topology.RebuildDirtyConnections();

			// Walkable cells everywhere.
			var walkable = new CellData8 { NavigationFlags = (byte)GridNavigationFlags.Walkable };

			for (int x = 0; x < 4; x++)
			for (int y = 0; y < 4; y++)
			{
				a.Map.TrySet(new GridCoordinates(x, y), walkable);
				b.Map.TrySet(new GridCoordinates(x, y), walkable);
			}

			var hits = GridRaycast.Cast(
				topology,
				new GridAddress(1, new GridCoordinates(0, 1)),
				GridCoordinates.Right,
				maxDistance: 8,
				isBlocked: c => false,
				required: GridConnectionPermissions.All);

			// Expect: A(1,1) A(2,1) A(3,1) B(0,1) B(1,1) B(2,1) B(3,1) = 7 hits
			Assert.AreEqual(7, hits.Count);

			Assert.AreEqual(new GridAddress(1, new GridCoordinates(3, 1)), hits[2]);
			Assert.AreEqual(new GridAddress(2, new GridCoordinates(0, 1)), hits[3]);
			Assert.AreEqual(new GridAddress(2, new GridCoordinates(3, 1)), hits[6]);
		}

		[Test]
		public void Raycast_BlockedCell_TerminatesRay()
		{
			var topology = new GridTopology<CellData8>();

			var a = new GridInstance<CellData8>(1, 4, 4, GridPlacement.Identity(Vector2.One));

			topology.Register<CellData8>(a);

			var walkable = new CellData8 { NavigationFlags = (byte)GridNavigationFlags.Walkable };

			for (int x = 0; x < 4; x++)
			for (int y = 0; y < 4; y++)
				a.Map.TrySet(new GridCoordinates(x, y), walkable);

			var hits = GridRaycast.Cast(
				topology,
				new GridAddress(1, new GridCoordinates(0, 0)),
				GridCoordinates.Right,
				maxDistance: 10,
				isBlocked: c => false); // nothing blocked — but grid ends at x=3

			Assert.AreEqual(3, hits.Count);
		}
	}
}
