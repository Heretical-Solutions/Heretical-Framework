using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

using HereticalSolutions.Navmesh;
using HereticalSolutions.Pathfinding.Navmesh;

using NUnit.Framework;

namespace HereticalSolutions.Pathfinding.Navmesh.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the navmesh pathfinding contracts package. The
	/// package carries no implementation, so the surface is pinned by reflection
	/// and by the behavior of the value types and constants.
	/// </summary>
	[TestFixture]
	public class PathfindingContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IDetourNavmeshSource),
			typeof(IQueryableNavmesh),
			typeof(IPathfinder),
			typeof(IPathResult),
		};

		private static readonly Type[] ExpectedValueTypes =
		{
			typeof(PathCorner),
			typeof(PathRequest),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheEightPublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IQueryableNavmesh).Assembly.GetExportedTypes();

			Assert.AreEqual(8, exported.Length, "The contracts package must expose exactly eight public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.Pathfinding.Navmesh"),
				"Every public type must live in the normalized namespace HereticalSolutions.Pathfinding.Navmesh.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
			}

			foreach (Type expected in ExpectedValueTypes)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsValueType, $"{expected.Name} must be a value type (struct).");
			}

			Type settings = exported.Single(type => type == typeof(PathfindingQuerySettings));
			Assert.IsTrue(settings.IsClass, "PathfindingQuerySettings must be a class.");

			Type status = exported.Single(type => type == typeof(PathStatus));
			Assert.IsTrue(status.IsEnum, "PathStatus must be an enum.");
		}

		[Test]
		public void PathStatus_PreservesSourceValues()
		{
			Assert.AreEqual(0, (int)PathStatus.Success);
			Assert.AreEqual(1, (int)PathStatus.Partial);
			Assert.AreEqual(2, (int)PathStatus.StartNotFound);
			Assert.AreEqual(3, (int)PathStatus.EndNotFound);
			Assert.AreEqual(4, (int)PathStatus.NoPath);
			Assert.AreEqual(5, (int)PathStatus.InvalidInput);
			Assert.AreEqual(6, (int)PathStatus.NotReady);
			Assert.AreEqual(7, Enum.GetValues(typeof(PathStatus)).Length);
		}

		[Test]
		public void PathfindingQuerySettings_PreservesSourceDefaults()
		{
			PathfindingQuerySettings settings = new PathfindingQuerySettings();

			Assert.AreEqual(0xFFFF, settings.AreaMask);
			Assert.IsNotNull(settings.AreaCosts);
			Assert.AreEqual(17, settings.AreaCosts.Length);
			Assert.IsTrue(settings.AreaCosts.All(cost => cost == 1f));
			Assert.IsNull(settings.SnapSearchExtents);
			Assert.AreEqual(256, settings.MaxPathPolygons);

			PathfindingQuerySettings modified = new PathfindingQuerySettings
			{
				AreaMask = 0x0001,
				AreaCosts = new[] { 0f, 2f },
				SnapSearchExtents = new Vector3(1f, 1f, 1f),
				MaxPathPolygons = 8,
			};

			Assert.AreEqual(0x0001, modified.AreaMask);
			Assert.AreEqual(new[] { 0f, 2f }, modified.AreaCosts);
			Assert.AreEqual(new Vector3(1f, 1f, 1f), modified.SnapSearchExtents);
			Assert.AreEqual(8, modified.MaxPathPolygons);
		}

		[Test]
		public void PathCorner_PreservesFieldShapes()
		{
			FieldInfo position = typeof(PathCorner).GetField("Position");
			FieldInfo onNavmesh = typeof(PathCorner).GetField("OnNavmesh");
			FieldInfo area = typeof(PathCorner).GetField("Area");

			Assert.AreSame(typeof(Vector3), position.FieldType);
			Assert.AreSame(typeof(bool), onNavmesh.FieldType);
			Assert.AreSame(typeof(int), area.FieldType);
			Assert.AreEqual(3, typeof(PathCorner).GetFields().Length);
		}

		[Test]
		public void PathRequest_PreservesConstructorAndProperties()
		{
			PathfindingQuerySettings settings = new PathfindingQuerySettings();
			PathRequest request = new PathRequest(
				new Vector3(1f, 2f, 3f),
				new Vector3(4f, 5f, 6f),
				settings);

			Assert.AreEqual(new Vector3(1f, 2f, 3f), request.Start);
			Assert.AreEqual(new Vector3(4f, 5f, 6f), request.End);
			Assert.AreSame(settings, request.Settings);

			Assert.IsTrue(
				typeof(PathRequest).GetProperties().All(property => property.SetMethod == null),
				"PathRequest must expose get-only properties.");
		}

		[Test]
		public void PathfindingContract_PreservesMemberSignatures()
		{
			Type queryable = typeof(IQueryableNavmesh);
			Assert.IsTrue(queryable.GetInterfaces().Contains(typeof(IDisposable)), "IQueryableNavmesh must extend IDisposable.");
			Assert.AreEqual(2, queryable.GetProperties().Length);
			Assert.AreSame(typeof(bool), queryable.GetProperty("IsValid").PropertyType);
			Assert.AreSame(typeof(NavmeshBounds), queryable.GetProperty("Bounds").PropertyType);

			MethodInfo trySnap = queryable.GetMethod("TrySnap");
			AssertSignature(trySnap, typeof(bool), typeof(Vector3), typeof(Vector3), typeof(Vector3).MakeByRefType());

			MethodInfo createQueryable = typeof(IDetourNavmeshSource).GetMethod("CreateQueryable");
			Assert.AreEqual(1, typeof(IDetourNavmeshSource).GetMethods().Length);
			AssertSignature(createQueryable, typeof(IQueryableNavmesh));

			Type pathfinder = typeof(IPathfinder);
			Assert.AreEqual(2, pathfinder.GetMethods().Length);
			AssertSignature(
				pathfinder.GetMethod("FindPath"),
				typeof(IPathResult),
				typeof(PathRequest),
				typeof(IQueryableNavmesh));
			AssertSignature(
				pathfinder.GetMethod("FindPathAsync"),
				typeof(Task<IPathResult>),
				typeof(PathRequest),
				typeof(IQueryableNavmesh),
				typeof(CancellationToken));

			Type pathResult = typeof(IPathResult);
			Assert.AreEqual(5, pathResult.GetProperties().Length);
			Assert.AreSame(typeof(PathStatus), pathResult.GetProperty("Status").PropertyType);
			Assert.AreSame(typeof(bool), pathResult.GetProperty("IsSuccess").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<PathCorner>),
				pathResult.GetProperty("Corners").PropertyType);
			Assert.AreSame(typeof(float), pathResult.GetProperty("Length").PropertyType);
			Assert.AreSame(typeof(int), pathResult.GetProperty("PolygonsTraversed").PropertyType);
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}
	}
}