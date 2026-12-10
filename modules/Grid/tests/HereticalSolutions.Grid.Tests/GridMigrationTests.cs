using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.Grid.Tests
{
	[TestFixture]
	public class GridMigrationTests
	{
		[Test]
		public void Permissions_RequireEveryRequestedFlag_ForAll256Combinations()
		{
			for (int granted = 0; granted < 16; granted++)
			for (int required = 0; required < 16; required++)
			{
				// Independent per-bit oracle: reject whenever any requested bit is absent.
				bool expected = true;
				for (int bit = 1; bit <= 8; bit <<= 1)
					if ((required & bit) != 0 && (granted & bit) == 0)
						expected = false;

				bool actual = ((GridConnectionPermissions)granted).Allows(
					(GridConnectionPermissions)required);

				Assert.AreEqual(expected, actual, $"granted={granted:X1}, required={required:X1}");
			}
		}

		[Test]
		public void Occupancy_UsesFullAddressKeys_AtTruncationBoundaries()
		{
			int[] gridIds =
			{
				int.MinValue, -1, 0, 1, 65535, 65536, 65537, int.MaxValue,
			};
			GridCoordinates[] coordinates =
			{
				new GridCoordinates(0, 0),
				new GridCoordinates(1, 1),
				new GridCoordinates(-1, -1),
				new GridCoordinates(8388607, 8388608),
				new GridCoordinates(8388608, -8388608),
				new GridCoordinates(16777215, 16777216),
				new GridCoordinates(16777216, -16777216),
				new GridCoordinates(int.MinValue, int.MaxValue),
			};

			var addresses = new List<GridAddress>();
			var occupancy = new GridOccupancy<string>();

			foreach (int gridId in gridIds)
			foreach (var coords in coordinates)
			{
				var address = new GridAddress(gridId, coords);
				string entity = $"entity-{addresses.Count}";
				addresses.Add(address);

				Assert.IsTrue(occupancy.Add(address, entity));
			}

			for (int i = 0; i < addresses.Count; i++)
			{
				string entity = $"entity-{i}";
				Assert.IsTrue(occupancy.TryGetLocation(entity, out var located));
				Assert.AreEqual(addresses[i], located);
				Assert.IsTrue(occupancy.HasEntities(addresses[i]), addresses[i].ToString());

				var entities = occupancy.GetEntities(addresses[i]);
				Assert.AreEqual(1, entities.Length, addresses[i].ToString());
				Assert.AreEqual(entity, entities[0], addresses[i].ToString());
			}

			occupancy.ClearGrid(1);

			foreach (var address in addresses)
			{
				Assert.AreEqual(address.GridId != 1, occupancy.HasEntities(address), address.ToString());
			}

			occupancy.Clear();
			foreach (var address in addresses)
				Assert.IsFalse(occupancy.HasEntities(address));
		}

		[Test]
		public void PlacementChange_SynchronizesBaseDerivedInstance()
		{
			var topology = new GridTopology<CellData8>();
			var grid = new GridInstance<CellData8>(
				1, 2, 2, GridPlacement.Identity(Vector2.One));
			topology.Register<CellData8>(grid);

			var moved = new GridPlacement(
				new Vector3(10f, 2f, -3f), Quaternion.Identity, new Vector2(2f, 3f));
			topology.SetPlacement(1, moved);

			Assert.AreEqual(moved, grid.Placement);
			Assert.IsTrue(topology.TryGetPlacement(1, out var registered));
			Assert.AreEqual(moved, registered);
		}

		[Test]
		public void AutoEdges_NonSquareTiles_ConnectAllFourDirections()
		{
			var tileSize = new Vector2(2f, 3f);
			var identity = GridPlacement.Identity(tileSize);
			Vector3[] origins =
			{
				new Vector3(4f, 0f, 0f),
				new Vector3(-4f, 0f, 0f),
				new Vector3(0f, 0f, 6f),
				new Vector3(0f, 0f, -6f),
			};
			GridCoordinates[] outside =
			{
				new GridCoordinates(2, 0),
				new GridCoordinates(-1, 0),
				new GridCoordinates(0, 2),
				new GridCoordinates(0, -1),
			};
			GridCoordinates[] expected =
			{
				new GridCoordinates(0, 0),
				new GridCoordinates(1, 0),
				new GridCoordinates(0, 0),
				new GridCoordinates(0, 1),
			};

			for (int direction = 0; direction < 4; direction++)
			{
				var topology = new GridTopology<CellData8>();
				var a = new GridInstance<CellData8>(1, 2, 2, identity);
				var b = new GridInstance<CellData8>(
					2, 2, 2, new GridPlacement(origins[direction], Quaternion.Identity, tileSize));
				topology.Register<CellData8>(a);
				topology.Register<CellData8>(b);

				bool resolved = topology.TryResolve(
					new GridAddress(1, outside[direction]),
					GridConnectionPermissions.Navigation,
					out var actual);

				Assert.IsTrue(resolved, $"direction={direction}");
				Assert.AreEqual(new GridAddress(2, expected[direction]), actual, $"direction={direction}");
			}
		}

		[Test]
		public void Resolve_ThreeByThreeNeighborhood_MatchesGlobalCellOracle()
		{
			const int size = 4;
			var topology = new GridTopology<CellData8>();
			var instances = new Dictionary<(int X, int Y), GridInstance<CellData8>>();

			for (int gx = -1; gx <= 1; gx++)
			for (int gy = -1; gy <= 1; gy++)
			{
				if (gx == 0 && gy == 0)
					continue;

				var instance = CreateNeighborhoodGrid(gx, gy, size);
				instances.Add((gx, gy), instance);
				topology.Register<CellData8>(instance);
			}

			var center = CreateNeighborhoodGrid(0, 0, size);
			instances.Add((0, 0), center);
			topology.Register<CellData8>(center);

			// Complete one-cell-extended state space around a 4x4 center: all 36 addresses,
			// including every edge, corner, and interior candidate.
			for (int x = -1; x <= size; x++)
			for (int y = -1; y <= size; y++)
			{
				int gx = FloorDiv(x, size);
				int gy = FloorDiv(y, size);
				var expected = new GridAddress(
					GridId(gx, gy),
					new GridCoordinates(Mod(x, size), Mod(y, size)));

				bool resolved = topology.TryResolve(
					new GridAddress(center.GridId, new GridCoordinates(x, y)),
					GridConnectionPermissions.Navigation,
					out var actual);

				Assert.IsTrue(resolved, $"candidate=({x},{y})");
				Assert.AreEqual(expected, actual, $"candidate=({x},{y})");
			}
		}

		[Test]
		public void Resolve_AllowsEightTransitions_RejectsNineAndCycles()
		{
			var eight = CreatePortalChain(8, GridConnectionPermissions.Navigation);
			Assert.IsTrue(eight.TryResolve(
				new GridAddress(0, new GridCoordinates(4, 0)),
				GridConnectionPermissions.Navigation,
				out var resolved));
			Assert.AreEqual(new GridAddress(8, new GridCoordinates(0, 0)), resolved);

			var nine = CreatePortalChain(9, GridConnectionPermissions.Navigation);
			Assert.IsFalse(nine.TryResolve(
				new GridAddress(0, new GridCoordinates(4, 0)),
				GridConnectionPermissions.Navigation,
				out _));

			var cycle = new GridTopology<CellData8>();
			RegisterIsolatedGrid(cycle, 0);
			RegisterIsolatedGrid(cycle, 1);
			ConnectOneWay(cycle, 0, new GridCoordinates(3, 0), 1, new GridCoordinates(-1, 0), GridConnectionPermissions.Navigation);
			ConnectOneWay(cycle, 1, new GridCoordinates(0, 0), 0, new GridCoordinates(4, 0), GridConnectionPermissions.Navigation);
			Assert.IsFalse(cycle.TryResolve(
				new GridAddress(0, new GridCoordinates(4, 0)),
				GridConnectionPermissions.Navigation,
				out _));
		}

		[Test]
		public void ChunkedMap_TrySetChunk_RequiresLoadedOrActiveResidency()
		{
			var map = new ChunkedGridMap<CellData8>(chunkSize: 2);
			var coords = new ChunkCoordinates(0, 0);
			var cells = new CellData8[4];
			bool? acceptedWhileLoading = null;

			map.OnChunkStateChanged += (chunk, state) =>
			{
				if (state == ChunkState.Loading)
					acceptedWhileLoading = map.TrySetChunk(chunk, cells);
			};

			Assert.IsFalse(map.TrySetChunk(coords, cells), "Unloaded");
			map.LoadChunk(coords);
			Assert.IsNotNull(acceptedWhileLoading);
			Assert.IsFalse(acceptedWhileLoading.Value, "Loading is not readable residency");
			Assert.IsTrue(map.TrySetChunk(coords, cells), "Loaded");
			map.ActivateChunk(coords);
			Assert.IsTrue(map.TrySetChunk(coords, cells), "Active");
			Assert.IsTrue(map.UnloadChunk(coords));
			Assert.IsFalse(map.TrySetChunk(coords, cells), "Unloaded again");
		}

		[Test]
		public void LineOfSight_CrossGridPath_UsesTopologyCapacityBudget()
		{
			var topology = new GridTopology<CellData8>();
			var identity = GridPlacement.Identity(Vector2.One);
			topology.Register<CellData8>(new GridInstance<CellData8>(1, 4, 4, identity));
			topology.Register<CellData8>(new GridInstance<CellData8>(
				2, 4, 4, new GridPlacement(new Vector3(4f, 0f, 0f), Quaternion.Identity, Vector2.One)));

			// Seven forward steps are required, while the source endpoint delta budget was
			// only dx + dy + 4 = 7 loop iterations including the starting address.
			Assert.IsTrue(GridLineOfSight.HasLineOfSight(
				topology,
				new GridAddress(1, new GridCoordinates(0, 0)),
				new GridAddress(2, new GridCoordinates(3, 0)),
				_ => false));
		}

		[Test]
		public void LineOfSight_VisibilityPortalCycle_Terminates()
		{
			var cycle = new GridTopology<CellData8>();
			RegisterIsolatedGrid(cycle, 0);
			RegisterIsolatedGrid(cycle, 1);
			ConnectOneWay(cycle, 0, new GridCoordinates(3, 0), 1, new GridCoordinates(-1, 0), GridConnectionPermissions.Visibility);
			ConnectOneWay(cycle, 1, new GridCoordinates(0, 0), 0, new GridCoordinates(4, 0), GridConnectionPermissions.Visibility);

			Assert.IsFalse(GridLineOfSight.HasLineOfSight(
				cycle,
				new GridAddress(0, new GridCoordinates(0, 0)),
				new GridAddress(0, new GridCoordinates(8, 0)),
				_ => false));
		}

		private static GridInstance<CellData8> CreateNeighborhoodGrid(int gx, int gy, int size)
		{
			return new GridInstance<CellData8>(
				GridId(gx, gy),
				size,
				size,
				new GridPlacement(
					new Vector3(gx * size, 0f, gy * size),
					Quaternion.Identity,
					Vector2.One));
		}

		private static int GridId(int gx, int gy) => (gx + 1) * 3 + (gy + 1) + 1;

		private static int FloorDiv(int value, int divisor)
		{
			int result = value / divisor;
			if (value % divisor != 0 && value < 0)
				result--;
			return result;
		}

		private static int Mod(int value, int divisor)
		{
			int result = value % divisor;
			return result < 0 ? result + divisor : result;
		}

		private static GridTopology<CellData8> CreatePortalChain(
			int transitions,
			GridConnectionPermissions permissions)
		{
			var topology = new GridTopology<CellData8>();
			for (int i = 0; i <= transitions; i++)
				RegisterIsolatedGrid(topology, i);

			for (int i = 0; i < transitions; i++)
			{
				var source = i == 0 ? new GridCoordinates(3, 0) : new GridCoordinates(0, 0);
				var target = i == transitions - 1
					? new GridCoordinates(0, 0)
					: new GridCoordinates(-1, 0);
				ConnectOneWay(topology, i, source, i + 1, target, permissions);
			}

			return topology;
		}

		private static void RegisterIsolatedGrid(GridTopology<CellData8> topology, int gridId)
		{
			topology.Register<CellData8>(new GridInstance<CellData8>(
				gridId, 4, 4, GridPlacement.Identity(Vector2.One)));
		}

		private static void ConnectOneWay(
			GridTopology<CellData8> topology,
			int sourceGrid,
			GridCoordinates source,
			int targetGrid,
			GridCoordinates target,
			GridConnectionPermissions permissions)
		{
			topology.Connect(new GridConnection(
				new GridAddress(sourceGrid, source),
				new GridAddress(targetGrid, target),
				GridConnectionKind.Portal,
				permissions,
				bidirectional: false));
		}
	}
}
