using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.Navmesh;

using NUnit.Framework;

namespace HereticalSolutions.Navmesh.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the navmesh contracts package. The package carries
	/// no implementation, so the surface is pinned by reflection and by the
	/// behavior of the value types and constants.
	/// </summary>
	[TestFixture]
	public class NavmeshContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(INavmesh),
			typeof(INavmeshBuilder),
			typeof(INavmeshGeometrySource),
			typeof(INavmeshSettings),
		};

		private static readonly Type[] ExpectedValueTypes =
		{
			typeof(NavmeshBakeInfo),
			typeof(NavmeshBounds),
			typeof(NavmeshPolygon),
			typeof(NavmeshVertexSource),
			typeof(OffMeshLinkDefinition),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheTenPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(INavmesh).Assembly.GetExportedTypes();

			Assert.AreEqual(10, exported.Length, "The contracts package must expose exactly ten public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.Navmesh"),
				"Every public type must live in the normalized namespace HereticalSolutions.Navmesh.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
			}

			Type areas = exported.Single(type => type == typeof(NavmeshAreas));
			Assert.IsTrue(areas.IsAbstract && areas.IsSealed, "NavmeshAreas must be a static class.");

			foreach (Type expected in ExpectedValueTypes)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsValueType, $"{expected.Name} must be a value type (struct).");
			}

			Assert.IsTrue(
				typeof(NavmeshBakeInfo).GetProperties().All(property => property.SetMethod == null),
				"NavmeshBakeInfo must expose get-only properties.");
			Assert.IsTrue(
				typeof(NavmeshBounds).GetProperties().All(property => property.SetMethod == null),
				"NavmeshBounds must expose get-only properties.");
		}

		[Test]
		public void NavmeshAreas_PreservesSourceConstantValues()
		{
			Assert.AreEqual(0, NavmeshAreas.NotWalkable);
			Assert.AreEqual(1, NavmeshAreas.Walkable);
			Assert.AreEqual(16, NavmeshAreas.MaxAreaId);
		}

		[Test]
		public void NavmeshBounds_CenterSizeConstructorDerivesExtents()
		{
			NavmeshBounds bounds = new NavmeshBounds(new Vector3(1f, 2f, 3f), new Vector3(2f, 4f, 6f));

			Assert.AreEqual(new Vector3(1f, 2f, 3f), bounds.Center);
			Assert.AreEqual(new Vector3(2f, 4f, 6f), bounds.Size);
			Assert.AreEqual(new Vector3(0f, 0f, 0f), bounds.Min);
			Assert.AreEqual(new Vector3(2f, 4f, 6f), bounds.Max);
		}

		[Test]
		public void NavmeshBounds_MinMaxConstructorDerivesCenterAndSize()
		{
			NavmeshBounds bounds = new NavmeshBounds(
				new Vector3(-1f, -2f, -3f),
				new Vector3(3f, 4f, 5f),
				true);

			Assert.AreEqual(new Vector3(1f, 1f, 1f), bounds.Center);
			Assert.AreEqual(new Vector3(4f, 6f, 8f), bounds.Size);
			Assert.AreEqual(new Vector3(-1f, -2f, -3f), bounds.Min);
			Assert.AreEqual(new Vector3(3f, 4f, 5f), bounds.Max);
		}

		[Test]
		public void NavmeshBounds_ContainsIsInclusiveOnEveryAxis()
		{
			NavmeshBounds bounds = new NavmeshBounds(
				new Vector3(-1f, -1f, -1f),
				new Vector3(1f, 1f, 1f),
				true);

			Assert.IsTrue(bounds.Contains(Vector3.Zero), "The center must be contained.");
			Assert.IsTrue(
				bounds.Contains(new Vector3(1f, 0f, 0f)),
				"A point exactly on the maximum face must be contained.");
			Assert.IsTrue(
				bounds.Contains(new Vector3(-1f, 0f, 0f)),
				"A point exactly on the minimum face must be contained.");
			Assert.IsFalse(bounds.Contains(new Vector3(1.1f, 0f, 0f)), "A point beyond Max.X must not be contained.");
			Assert.IsFalse(bounds.Contains(new Vector3(0f, -1.1f, 0f)), "A point below Min.Y must not be contained.");
			Assert.IsFalse(bounds.Contains(new Vector3(0f, 0f, 1.1f)), "A point beyond Max.Z must not be contained.");
		}

		[Test]
		public void NavmeshBakeInfo_PreservesConstructorAndProperties()
		{
			NavmeshBakeInfo info = new NavmeshBakeInfo(0.5f, 0.2f, 2f, 0.6f, 0.9f, 45f, "bake-version");

			Assert.AreEqual(0.5f, info.CellSize);
			Assert.AreEqual(0.2f, info.CellHeight);
			Assert.AreEqual(2f, info.AgentHeight);
			Assert.AreEqual(0.6f, info.AgentRadius);
			Assert.AreEqual(0.9f, info.AgentMaxClimb);
			Assert.AreEqual(45f, info.AgentMaxSlope);
			Assert.AreEqual("bake-version", info.DotRecastVersion);

			NavmeshBakeInfo defaultInfo = default;
			Assert.AreEqual(0f, defaultInfo.CellSize);
			Assert.AreEqual(0f, defaultInfo.AgentMaxSlope);
			Assert.IsNull(defaultInfo.DotRecastVersion);
		}

		[Test]
		public void GeometryValueTypes_PreserveFieldShapes()
		{
			FieldInfo polygonOffset = typeof(NavmeshPolygon).GetField("TriangleOffset");
			FieldInfo polygonCount = typeof(NavmeshPolygon).GetField("TriangleCount");
			FieldInfo polygonArea = typeof(NavmeshPolygon).GetField("Area");
			Assert.AreSame(typeof(int), polygonOffset.FieldType);
			Assert.AreSame(typeof(int), polygonCount.FieldType);
			Assert.AreSame(typeof(int), polygonArea.FieldType);
			Assert.AreEqual(3, typeof(NavmeshPolygon).GetFields().Length);

			FieldInfo sourceVertices = typeof(NavmeshVertexSource).GetField("Vertices");
			FieldInfo sourceTriangles = typeof(NavmeshVertexSource).GetField("Triangles");
			FieldInfo sourceArea = typeof(NavmeshVertexSource).GetField("Area");
			Assert.AreSame(typeof(Vector3[]), sourceVertices.FieldType);
			Assert.AreSame(typeof(int[]), sourceTriangles.FieldType);
			Assert.AreSame(typeof(int), sourceArea.FieldType);
			Assert.AreEqual(3, typeof(NavmeshVertexSource).GetFields().Length);

			Assert.AreSame(typeof(Vector3), typeof(OffMeshLinkDefinition).GetField("Start").FieldType);
			Assert.AreSame(typeof(Vector3), typeof(OffMeshLinkDefinition).GetField("End").FieldType);
			Assert.AreSame(typeof(float), typeof(OffMeshLinkDefinition).GetField("Radius").FieldType);
			Assert.AreSame(typeof(int), typeof(OffMeshLinkDefinition).GetField("Area").FieldType);
			Assert.AreSame(typeof(bool), typeof(OffMeshLinkDefinition).GetField("Bidirectional").FieldType);
			Assert.AreEqual(5, typeof(OffMeshLinkDefinition).GetFields().Length);
		}

		[Test]
		public void NavmeshContract_PreservesMemberSignatures()
		{
			Type navmesh = typeof(INavmesh);
			Assert.AreEqual(7, navmesh.GetProperties().Length);
			Assert.AreSame(
				typeof(IReadOnlyList<Vector3>),
				navmesh.GetProperty("Vertices").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<int>),
				navmesh.GetProperty("Triangles").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<NavmeshPolygon>),
				navmesh.GetProperty("Polygons").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<OffMeshLinkDefinition>),
				navmesh.GetProperty("OffMeshLinks").PropertyType);
			Assert.AreSame(typeof(NavmeshBounds), navmesh.GetProperty("Bounds").PropertyType);
			Assert.AreSame(typeof(bool), navmesh.GetProperty("IsValid").PropertyType);
			Assert.AreSame(typeof(NavmeshBakeInfo), navmesh.GetProperty("BakeInfo").PropertyType);

			MethodInfo build = typeof(INavmeshBuilder).GetMethod("Build");
			Assert.AreEqual(1, typeof(INavmeshBuilder).GetMethods().Length);
			AssertSignature(build, typeof(INavmesh), typeof(NavmeshBounds), typeof(INavmeshSettings), typeof(INavmeshGeometrySource));

			Type geometrySource = typeof(INavmeshGeometrySource);
			Assert.AreEqual(2, geometrySource.GetProperties().Length);
			Assert.AreSame(
				typeof(IReadOnlyList<NavmeshVertexSource>),
				geometrySource.GetProperty("Meshes").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<OffMeshLinkDefinition>),
				geometrySource.GetProperty("OffMeshLinks").PropertyType);

			Type settings = typeof(INavmeshSettings);
			Assert.AreEqual(13, settings.GetProperties().Length);
			AssertSignatureTypes(
				settings,
				typeof(float), typeof(float), typeof(float), typeof(float), typeof(float), typeof(float),
				typeof(int), typeof(int), typeof(float), typeof(float), typeof(float), typeof(float),
				typeof(bool));
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}

		private static void AssertSignatureTypes(Type contract, params Type[] propertyTypes)
		{
			Type[] actual = contract.GetProperties().Select(property => property.PropertyType).ToArray();
			CollectionAssert.AreEqual(propertyTypes, actual, $"{contract.Name} property type sequence mismatch.");
		}
	}
}