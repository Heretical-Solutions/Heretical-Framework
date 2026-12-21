using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using System.Numerics;

namespace HereticalSolutions.Navmesh.Tests
{
	[TestFixture]
	public class RecastNavmeshBuilderTests
	{
		private RecastNavmeshBuilder _builder;

		private NavmeshSettings _settings;

		[SetUp]
		public void SetUp()
		{
			_builder = new RecastNavmeshBuilder(null);
			_settings = new NavmeshSettings();
		}

		[Test]
		public void FlatQuad_BuildsValidNavmesh()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource> { TestGeometrySource.Quad(0f, NavmeshAreas.Walkable) },
			};

			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			Assert.IsTrue(navmesh.IsValid, "flat quad should produce a valid navmesh");
			Assert.GreaterOrEqual(navmesh.Vertices.Count, 3);
			Assert.Greater(navmesh.Triangles.Count, 0);
			Assert.AreEqual(0, navmesh.Triangles.Count % 3, "triangle buffer must be a multiple of 3");
			Assert.Greater(navmesh.Polygons.Count, 0);
			Assert.AreEqual(_settings.CellSize, navmesh.BakeInfo.CellSize);
			Assert.IsFalse(string.IsNullOrEmpty(navmesh.BakeInfo.DotRecastVersion));

			Assert.IsTrue(navmesh.Polygons.All(p => p.Area == NavmeshAreas.Walkable), "all polygons should be walkable");
		}

		[Test]
		public void IdenticalInputs_ProduceIdenticalBuffers()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource> { TestGeometrySource.Quad(0f, NavmeshAreas.Walkable) },
			};

			var first = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);
			var second = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			Assert.AreEqual(first.Vertices.Count, second.Vertices.Count);
			Assert.AreEqual(first.Triangles.Count, second.Triangles.Count);
			Assert.IsTrue(first.Triangles.SequenceEqual(second.Triangles));

			for (int i = 0; i < first.Vertices.Count; i++)
				Assert.AreEqual(first.Vertices[i], second.Vertices[i]);
		}

		[Test]
		public void PerSourceAreas_AreStampedOnPolygons()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource>
				{
					TestGeometrySource.Quad(0f, NavmeshAreas.Walkable, -5f, 0f, -5f, 5f),
					TestGeometrySource.Quad(0f, 3, 0f, 5f, -5f, 5f),
				},
			};

			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			var areas = navmesh.Polygons.Select(p => p.Area).Distinct().ToList();
			Assert.IsTrue(areas.Contains(3), $"area 3 should be present (got {string.Join(",", areas)})");
		}

		[Test]
		public void NotWalkableInput_ProducesNoWalkablePolygons()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource> { TestGeometrySource.Quad(0f, NavmeshAreas.NotWalkable) },
			};

			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			Assert.IsTrue(
				navmesh.Polygons.Count == 0 || navmesh.Polygons.All(p => p.Area == NavmeshAreas.NotWalkable),
				"not-walkable input must not produce walkable polygons");
		}

		[Test]
		public void EmptySource_ProducesInvalidNavmesh_WithoutThrowing()
		{
			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, new TestGeometrySource());

			Assert.IsFalse(navmesh.IsValid);
		}

		[Test]
		public void GeometryOutsideBounds_ProducesInvalidNavmesh_WithoutThrowing()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource> { TestGeometrySource.Quad(0f, NavmeshAreas.Walkable, 100f, 110f, 100f, 110f) },
			};

			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			Assert.IsFalse(navmesh.IsValid);
		}

		[Test]
		public void OffMeshLinks_AreRecordedOnResult()
		{
			var source = new TestGeometrySource
			{
				Meshes = new List<NavmeshVertexSource> { TestGeometrySource.Quad(0f, NavmeshAreas.Walkable) },
				OffMeshLinks = new List<OffMeshLinkDefinition>
				{
					new OffMeshLinkDefinition
					{
						Start = new Vector3(-2f, 0f, 0f),
						End = new Vector3(2f, 0f, 0f),
						Radius = 0.5f,
						Area = 4,
						Bidirectional = true,
					},
				},
			};

			var navmesh = _builder.Build(TestGeometrySource.DefaultBounds, _settings, source);

			Assert.IsTrue(navmesh.IsValid);
			Assert.AreEqual(1, navmesh.OffMeshLinks.Count);
		}

		[Test]
		public void SettingsValidation_RejectsNegativeCellSize()
		{
			var settings = new NavmeshSettings { CellSize = -1f };
			var issues = new List<string>();

			Assert.IsFalse(settings.Validate(issues));
			Assert.Greater(issues.Count, 0);
		}
	}
}