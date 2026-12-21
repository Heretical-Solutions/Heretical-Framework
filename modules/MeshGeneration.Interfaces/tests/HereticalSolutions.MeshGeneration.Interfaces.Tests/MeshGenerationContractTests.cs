using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.Math;
using HereticalSolutions.MeshGeneration;
using HereticalSolutions.Splines;

using NUnit.Framework;

namespace HereticalSolutions.MeshGeneration.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the mesh generation contracts package. The package
	/// carries no generators or deformers, so the surface is pinned by reflection
	/// and by the behavior of the imported interchange, builder, and profile types.
	/// </summary>
	[TestFixture]
	public class MeshGenerationContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(ILattice),
			typeof(IMeshFactory),
			typeof(IProfile2D),
		};

		private static readonly Type[] ExpectedSealedClasses =
		{
			typeof(CircleProfile),
			typeof(RectangleProfile),
			typeof(PolylineProfile),
			typeof(MeshBuilder),
		};

		private static void AssertSignature(
			MethodInfo method,
			Type returnType,
			params Type[] parameterTypes)
		{
			Assert.AreEqual(returnType, method.ReturnType, $"{method.Name} must return {returnType.Name}.");
			CollectionAssert.AreEqual(
				parameterTypes,
				method.GetParameters().Select(parameter => parameter.ParameterType),
				$"{method.Name} parameter mismatch.");
		}

		[Test]
		public void ContractSurface_ExposesExactlyTheTenPublicTypesInOneNamespace()
		{
			Assembly assembly = typeof(MeshData).Assembly;

			Assert.AreEqual(
				"HereticalSolutions.MeshGeneration.Interfaces",
				assembly.GetName().Name,
				"The contracts package must build the HereticalSolutions.MeshGeneration.Interfaces assembly.");

			Type[] exported = assembly.GetExportedTypes();

			Assert.AreEqual(10, exported.Length, "The contracts package must expose exactly ten public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.MeshGeneration"),
				"Every public type must live in the source namespace HereticalSolutions.MeshGeneration.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
			}

			Type primitive = exported.Single(type => type == typeof(EPrimitive));
			Assert.IsTrue(primitive.IsEnum, "EPrimitive must be an enum.");

			foreach (Type expected in ExpectedSealedClasses)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsClass && actual.IsSealed, $"{expected.Name} must be a sealed class.");
			}

			Type meshData = exported.Single(type => type == typeof(MeshData));
			Assert.IsTrue(meshData.IsClass && !meshData.IsSealed, "MeshData must be an open class.");

			Type profileOps = exported.Single(type => type == typeof(ProfileOps));
			Assert.IsTrue(profileOps.IsAbstract && profileOps.IsSealed, "ProfileOps must be a static class.");
		}

		[Test]
		public void EPrimitive_PreservesSourceDeclarationOrder()
		{
			CollectionAssert.AreEqual(
				new[]
				{
					"Box", "RoundedBox", "UVSphere", "Icosphere", "Cylinder", "Cone",
					"Capsule", "Torus", "Tube", "Plane", "Grid", "Prism", "Pyramid",
					"Arrow", "Tetrahedron", "Octahedron", "Icosahedron", "Dodecahedron",
					"Quad", "Disc", "Ring", "RegularPolygon",
				},
				Enum.GetNames(typeof(EPrimitive)));

			CollectionAssert.AreEqual(
				Enumerable.Range(0, 22).ToArray(),
				Enum.GetValues(typeof(EPrimitive)).Cast<int>().ToArray());
		}

		[Test]
		public void MeshFactoryContract_PreservesMethodSignatures()
		{
			MethodInfo[] methods = typeof(IMeshFactory).GetMethods();

			Assert.AreEqual(7, methods.Length, "IMeshFactory must declare exactly seven methods.");

			MethodInfo generate = methods.Single(method => method.Name == "Generate");
			AssertSignature(generate, typeof(MeshData), typeof(EPrimitive), typeof(object));
			Assert.IsTrue(generate.GetParameters()[1].IsOptional, "Generate settings must be optional.");

			MethodInfo extrude = methods.Single(method => method.Name == "Extrude");
			AssertSignature(extrude, typeof(MeshData), typeof(IProfile2D), typeof(float), typeof(bool), typeof(bool));
			Assert.AreEqual(true, (bool)extrude.GetParameters()[2].DefaultValue);
			Assert.AreEqual(true, (bool)extrude.GetParameters()[3].DefaultValue);

			MethodInfo lathe = methods.Single(method => method.Name == "Lathe");
			AssertSignature(lathe, typeof(MeshData), typeof(IProfile2D), typeof(int), typeof(float));
			Assert.AreEqual(360f, (float)lathe.GetParameters()[2].DefaultValue);

			MethodInfo sweep = methods.Single(method => method.Name == "Sweep");
			AssertSignature(sweep, typeof(MeshData), typeof(ISpline), typeof(IProfile2D), typeof(bool), typeof(bool), typeof(bool));
			Assert.AreEqual(false, (bool)sweep.GetParameters()[2].DefaultValue);
			Assert.AreEqual(true, (bool)sweep.GetParameters()[3].DefaultValue);
			Assert.AreEqual(true, (bool)sweep.GetParameters()[4].DefaultValue);

			MethodInfo ribbon = methods.Single(method => method.Name == "Ribbon");
			AssertSignature(ribbon, typeof(MeshData), typeof(ISpline), typeof(float), typeof(bool));
			Assert.AreEqual(false, (bool)ribbon.GetParameters()[2].DefaultValue);

			MethodInfo deformAlongSpline = methods.Single(method => method.Name == "DeformAlongSpline");
			AssertSignature(
				deformAlongSpline,
				typeof(MeshData),
				typeof(MeshData),
				typeof(ISpline),
				typeof(int),
				typeof(float));
			Assert.AreEqual(0, (int)deformAlongSpline.GetParameters()[2].DefaultValue);
			Assert.AreEqual(0f, (float)deformAlongSpline.GetParameters()[3].DefaultValue);

			MethodInfo deformLattice = methods.Single(method => method.Name == "DeformLattice");
			AssertSignature(deformLattice, typeof(MeshData), typeof(MeshData), typeof(ILattice), typeof(bool));
			Assert.AreEqual(true, (bool)deformLattice.GetParameters()[2].DefaultValue);
		}

		[Test]
		public void LatticeContract_PreservesMembers()
		{
			Assert.AreEqual(
				3,
				typeof(ILattice).GetMethods().Count(method => !method.IsSpecialName),
				"ILattice must declare exactly three methods (property accessors excluded).");
			Assert.AreEqual(2, typeof(ILattice).GetProperties().Length, "ILattice must declare exactly two properties.");

			PropertyInfo resolution = typeof(ILattice).GetProperty("Resolution");
			Assert.IsNotNull(resolution, "ILattice must declare Resolution.");
			Assert.AreEqual(typeof((int, int, int)), resolution.PropertyType);

			MethodInfo getHandleOffset = typeof(ILattice).GetMethod("GetHandleOffset");
			AssertSignature(getHandleOffset, typeof(Vector3), typeof(int), typeof(int), typeof(int));

			MethodInfo setHandleOffset = typeof(ILattice).GetMethod("SetHandleOffset");
			AssertSignature(setHandleOffset, typeof(void), typeof(int), typeof(int), typeof(int), typeof(Vector3));

			MethodInfo reset = typeof(ILattice).GetMethod("Reset");
			AssertSignature(reset, typeof(void));

			PropertyInfo localBounds = typeof(ILattice).GetProperty("LocalBounds");
			Assert.IsNotNull(localBounds, "ILattice must declare LocalBounds.");
			Assert.AreEqual(typeof(Bounds3), localBounds.PropertyType);
		}

		[Test]
		public void ProfileContract_PreservesMembersAndImplementations()
		{
			Assert.AreEqual(
				1,
				typeof(IProfile2D).GetMethods().Count(method => !method.IsSpecialName),
				"IProfile2D must declare exactly one method (property accessors excluded).");
			Assert.AreEqual(3, typeof(IProfile2D).GetProperties().Length, "IProfile2D must declare exactly three properties.");

			PropertyInfo outline = typeof(IProfile2D).GetProperty("Outline");
			Assert.IsNotNull(outline, "IProfile2D must declare Outline.");
			Assert.AreEqual(typeof(IReadOnlyList<Vector2>), outline.PropertyType);
			Assert.IsTrue(outline.CanRead && !outline.CanWrite);

			PropertyInfo closed = typeof(IProfile2D).GetProperty("Closed");
			Assert.IsNotNull(closed, "IProfile2D must declare Closed.");
			Assert.AreEqual(typeof(bool), closed.PropertyType);

			PropertyInfo outlineLength = typeof(IProfile2D).GetProperty("OutlineLength");
			Assert.IsNotNull(outlineLength, "IProfile2D must declare OutlineLength.");
			Assert.AreEqual(typeof(float), outlineLength.PropertyType);

			MethodInfo pointAtOutlineDistance = typeof(IProfile2D).GetMethod("PointAtOutlineDistance");
			AssertSignature(pointAtOutlineDistance, typeof(Vector2), typeof(float));

			foreach (Type implementation in ExpectedSealedClasses.Take(3))
			{
				Assert.IsTrue(
					typeof(IProfile2D).IsAssignableFrom(implementation),
					$"{implementation.Name} must implement IProfile2D.");
			}
		}

		[Test]
		public void ProfileBehavior_PreservesSourceGeometry()
		{
			CircleProfile circle = new CircleProfile(0.5f, 16);
			Assert.IsTrue(circle.Closed, "CircleProfile must be closed.");
			Assert.AreEqual(16, circle.Outline.Count);
			Assert.AreEqual(2f * MathF.PI * 0.5f, circle.OutlineLength, 1e-5f);

			Vector2 start = circle.PointAtOutlineDistance(0f);
			Assert.AreEqual(0.5f, start.X, 1e-5f);
			Assert.AreEqual(0f, start.Y, 1e-5f);

			Vector2 opposite = circle.PointAtOutlineDistance(circle.OutlineLength * 0.5f);
			Assert.AreEqual(-0.5f, opposite.X, 1e-5f);
			Assert.AreEqual(0f, opposite.Y, 1e-5f);

			RectangleProfile rectangle = new RectangleProfile(2f, 1f);
			Assert.IsTrue(rectangle.Closed, "RectangleProfile must be closed.");
			Assert.AreEqual(4, rectangle.Outline.Count);
			Assert.AreEqual(6f, rectangle.OutlineLength, 1e-5f);
			Assert.AreEqual(new Vector2(-1f, -0.5f), rectangle.PointAtOutlineDistance(0f));

			List<Vector2> points = new List<Vector2>
			{
				new Vector2(0f, 0f),
				new Vector2(3f, 0f),
				new Vector2(3f, 4f),
			};

			PolylineProfile open = new PolylineProfile(points, false);
			Assert.IsFalse(open.Closed);
			Assert.AreEqual(7f, open.OutlineLength, 1e-5f);
			Assert.AreEqual(new Vector2(3f, 0f), open.PointAtOutlineDistance(3f));
			Assert.AreEqual(new Vector2(3f, 4f), open.PointAtOutlineDistance(100f));

			PolylineProfile closed = new PolylineProfile(points, true);
			Assert.IsTrue(closed.Closed);
			Assert.AreEqual(12f, closed.OutlineLength, 1e-5f);

			Assert.AreEqual(7f, ProfileOps.ComputeOutlineLength(points, false), 1e-5f);
			Assert.AreEqual(12f, ProfileOps.ComputeOutlineLength(points, true), 1e-5f);
			Assert.AreEqual(new Vector2(0f, 0f), ProfileOps.PointAtDistance(points, 0f));
		}

		[Test]
		public void MeshBuilder_PreservesAccumulationAndBuildBehavior()
		{
			MeshBuilder builder = new MeshBuilder();
			Assert.AreEqual(0, builder.VertexCount);

			MeshData empty = builder.Build();
			Assert.AreEqual(0, empty.Vertices.Length);
			Assert.IsNull(empty.Normals);
			Assert.IsNull(empty.Tangents);
			Assert.IsNull(empty.UV);
			Assert.IsNull(empty.Colors);
			Assert.AreEqual(0, empty.Indices.Length);
			Assert.IsNull(empty.Submeshes);

			int first = builder.AddVertex(
				new Vector3(0f, 0f, 0f),
				new Vector3(0f, 1f, 0f),
				new Vector2(0.5f, 0.25f),
				new Vector4(1f, 0f, 0f, 1f),
				new Color32(255, 0, 0, 255));
			int second = builder.AddVertex(new Vector3(1f, 0f, 0f));
			int third = builder.AddVertex(new Vector3(1f, 1f, 0f));
			int fourth = builder.AddVertex(new Vector3(0f, 1f, 0f));
			Assert.AreEqual(0, first);
			Assert.AreEqual(1, second);
			Assert.AreEqual(2, third);
			Assert.AreEqual(3, fourth);
			Assert.AreEqual(4, builder.VertexCount);

			builder.AddTriangle(0, 1, 2);
			builder.AddQuad(0, 2, 3, 1);
			builder.BeginSubmesh();
			builder.AddTriangle(0, 1, 2);
			builder.EndSubmesh();

			MeshData mesh = builder.Build();
			CollectionAssert.AreEqual(
				new[] { 0, 1, 2, 0, 2, 3, 0, 3, 1, 0, 1, 2 },
				mesh.Indices);
			Assert.AreEqual(4, mesh.TriangleCount);
			Assert.AreEqual(4, mesh.VertexCount);
			Assert.AreEqual(1, mesh.Submeshes.Length);
			Assert.AreEqual((9, 3), mesh.Submeshes[0]);

			Assert.AreEqual(4, mesh.Normals.Length);
			Assert.AreEqual(new Vector3(0f, 1f, 0f), mesh.Normals[0]);
			Assert.AreEqual(default(Vector3), mesh.Normals[1]);
			Assert.AreEqual(4, mesh.UV.Length);
			Assert.AreEqual(new Vector2(0.5f, 0.25f), mesh.UV[0]);
			Assert.AreEqual(4, mesh.Tangents.Length);
			Assert.AreEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Tangents[0]);
			Assert.AreEqual(4, mesh.Colors.Length);
			Assert.AreEqual(new Color32(255, 0, 0, 255), mesh.Colors[0]);

			MeshBuilder autoClosed = new MeshBuilder();
			autoClosed.BeginSubmesh();
			autoClosed.AddTriangle(0, 0, 0);
			MeshData built = autoClosed.Build();
			Assert.AreEqual(1, built.Submeshes.Length);
			Assert.AreEqual((0, 3), built.Submeshes[0]);

			MeshBuilder noSubmesh = new MeshBuilder();
			noSubmesh.EndSubmesh();
			Assert.IsNull(noSubmesh.Build().Submeshes);
		}

		[Test]
		public void MeshData_PreservesInterchangeBehavior()
		{
			MeshData mesh = new MeshData();
			Assert.AreEqual(0, mesh.VertexCount);
			Assert.AreEqual(0, mesh.TriangleCount);
			Assert.IsNull(mesh.Normals);

			Bounds3 empty = mesh.Bounds;
			Assert.AreEqual(new Vector3(float.MaxValue), empty.Min);
			Assert.AreEqual(new Vector3(float.MinValue), empty.Max);

			mesh.InvalidateBounds();
			mesh.Vertices = new[]
			{
				new Vector3(1f, 2f, 3f),
				new Vector3(-1f, -2f, -3f),
			};
			mesh.Indices = new[] { 0, 1, 0 };
			Assert.AreEqual(2, mesh.VertexCount);
			Assert.AreEqual(1, mesh.TriangleCount);

			Bounds3 bounds = mesh.Bounds;
			Assert.AreEqual(new Vector3(-1f, -2f, -3f), bounds.Min);
			Assert.AreEqual(new Vector3(1f, 2f, 3f), bounds.Max);

			mesh.Vertices = new[] { new Vector3(5f, 0f, 0f) };
			Assert.AreEqual(
				new Vector3(-1f, -2f, -3f),
				mesh.Bounds.Min,
				"Bounds must stay cached until invalidated.");
			mesh.InvalidateBounds();
			Assert.AreEqual(new Vector3(5f, 0f, 0f), mesh.Bounds.Min);
			Assert.AreEqual(new Vector3(5f, 0f, 0f), mesh.Bounds.Max);
		}
	}
}