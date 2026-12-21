using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using HereticalSolutions.Navmesh;

using System.Numerics;

namespace HereticalSolutions.Pathfinding.Navmesh.Tests
{
	[TestFixture]
	public class DetourPathfinderTests
	{
		private RecastNavmeshBuilder _builder;

		private NavmeshSettings _settings;

		private DetourPathfinder _pathfinder;

		// Two adjacent quads: left walkable (area 1), right area 3.
		private INavmesh BuildTwoAreaNavmesh()
		{
			var source = new Source
			{
				Meshes = new List<NavmeshVertexSource>
				{
					Quad(0f, NavmeshAreas.Walkable, -5f, 0f),
					Quad(0f, 3, 0f, 5f),
				},
			};

			return _builder.Build(Bounds, _settings, source);
		}

		private static NavmeshBounds Bounds =>
			new NavmeshBounds(new Vector3(0f, 1f, 0f), new Vector3(20f, 10f, 20f));

		private static NavmeshVertexSource Quad(float y, int area, float x0, float x1)
		{
			return new NavmeshVertexSource
			{
				Vertices = new[]
				{
					new Vector3(x0, y, -5f), new Vector3(x1, y, -5f),
					new Vector3(x1, y, 5f), new Vector3(x0, y, 5f),
				},
				Triangles = new[] { 0, 2, 1, 0, 3, 2 },
				Area = area,
			};
		}

		private sealed class Source : INavmeshGeometrySource
		{
			public IReadOnlyList<NavmeshVertexSource> Meshes { get; set; } = new List<NavmeshVertexSource>();

			public IReadOnlyList<OffMeshLinkDefinition> OffMeshLinks { get; set; } = new List<OffMeshLinkDefinition>();
		}

		[SetUp]
		public void SetUp()
		{
			_builder = new RecastNavmeshBuilder(null);
			_settings = new NavmeshSettings();
			_pathfinder = new DetourPathfinder(null);
		}

		[Test]
		public void StraightPath_OnFlatNavmesh_Succeeds()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
				queryable);

			Assert.AreEqual(PathStatus.Success, result.Status);
			Assert.GreaterOrEqual(result.Corners.Count, 2);
			Assert.Greater(result.Length, 7f);
			Assert.Less(result.Length, 12f);
			Assert.Greater(result.PolygonsTraversed, 0);
		}

		[Test]
		public void Queries_DoNotRebuildNativeNavmesh()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			int buildsBefore = DetourNavmesh._nativeBuildCount;

			_pathfinder.FindPath(new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()), queryable);
			_pathfinder.FindPath(new PathRequest(new Vector3(-3f, 0.5f, 1f), new Vector3(3f, 0.5f, -1f), new PathfindingQuerySettings()), queryable);

			Assert.AreEqual(buildsBefore, DetourNavmesh._nativeBuildCount, "queries must never rebuild the native navmesh");
		}

		[Test]
		public void OffNavmeshStart_ProducesOffMeshLegCorner()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(-4f, 0.5f, 12f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
				queryable);

			Assert.AreEqual(PathStatus.Success, result.Status);
			Assert.Greater(result.Corners.Count, 0);
			Assert.IsFalse(result.Corners[0].OnNavmesh, "first corner should be the off-mesh leg");
		}

		[Test]
		public void UnSnappableStart_ReturnsStartNotFound()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var result = _pathfinder.FindPath(
				new PathRequest(
					new Vector3(-4f, 500f, 0f),
					new Vector3(4f, 0.5f, 0f),
					new PathfindingQuerySettings { SnapSearchExtents = new Vector3(1f, 1f, 1f) }),
				queryable);

			Assert.AreEqual(PathStatus.StartNotFound, result.Status);
		}

		[Test]
		public void AreaMask_ExcludesArea()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var result = _pathfinder.FindPath(
				new PathRequest(
					new Vector3(-4f, 0.5f, 0f),
					new Vector3(4f, 0.5f, 0f),
					new PathfindingQuerySettings { AreaMask = NavmeshAreaFlags.ToFlag(NavmeshAreas.Walkable) }),
				queryable);

			Assert.IsTrue(
				result.Status == PathStatus.Success && result.Corners.All(c => !c.OnNavmesh || c.Area != 3),
				$"excluded area must not be traversed (status {result.Status})");
		}

		[Test]
		public async Task ParallelAsyncQueries_AreRaceFree()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var tasks = Enumerable.Range(0, 8)
				.Select(i => _pathfinder.FindPathAsync(
					new PathRequest(
						new Vector3(-4f + i * 0.1f, 0.5f, 0f),
						new Vector3(4f, 0.5f, 0f),
						new PathfindingQuerySettings()),
					queryable))
				.ToArray();

			await Task.WhenAll(tasks);

			Assert.IsTrue(tasks.All(t => t.Result.Status == PathStatus.Success));
		}

		[Test]
		public void NaNInput_ReturnsInvalidInput()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(float.NaN, 0f, 0f), new Vector3(1f, 0f, 0f), new PathfindingQuerySettings()),
				queryable);

			Assert.AreEqual(PathStatus.InvalidInput, result.Status);
		}

		[Test]
		public void OffMeshLink_ConnectsIslands()
		{
			// Two disconnected islands bridged by an off-mesh link.
			var source = new Source
			{
				Meshes = new List<NavmeshVertexSource>
				{
					Quad(0f, NavmeshAreas.Walkable, -5f, -1f),
					Quad(0f, NavmeshAreas.Walkable, 1f, 5f),
				},
				OffMeshLinks = new List<OffMeshLinkDefinition>
				{
					new OffMeshLinkDefinition
					{
						Start = new Vector3(-1.2f, 0.2f, 0f),
						End = new Vector3(1.2f, 0.2f, 0f),
						Radius = 2f,
						Area = 5,
						Bidirectional = true,
					},
				},
			};

			var navmesh = _builder.Build(Bounds, _settings, source);
			Assert.IsTrue(navmesh.IsValid);

			var queryable = (DetourNavmesh)((IDetourNavmeshSource)navmesh).CreateQueryable();
			Assert.IsTrue(queryable.IsValid);

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
				queryable);

			Assert.AreEqual(PathStatus.Success, result.Status, "off-mesh link should bridge the islands");
			Assert.Greater(result.Corners.Count, 2, "link traversal should add corners");
		}

		[Test]
		public void TileDataRoundtrip_RestoresQueryable()
		{
			var queryable = (DetourNavmesh)((IDetourNavmeshSource)BuildTwoAreaNavmesh()).CreateQueryable();

			var bytes = queryable.EncodeTileData();
			Assert.IsNotNull(bytes);
			Assert.Greater(bytes.Length, 64);

			var restored = DetourNavmesh.FromTileData(bytes, Bounds, 6, null);
			Assert.IsTrue(restored.IsValid);

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(-4f, 0.5f, 0f), new Vector3(4f, 0.5f, 0f), new PathfindingQuerySettings()),
				restored);

			Assert.AreEqual(PathStatus.Success, result.Status);
		}

		[Test]
		public void EmptyQueryable_ReturnsNotReady()
		{
			var dead = DetourNavmesh.FromTileData(null, Bounds, 6, null);

			var result = _pathfinder.FindPath(
				new PathRequest(new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), null),
				dead);

			Assert.AreEqual(PathStatus.NotReady, result.Status);
		}
	}
}