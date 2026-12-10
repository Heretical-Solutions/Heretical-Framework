using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Tests
{
	[TestFixture]
	public class VolumesMigrationTests
	{
		[Test]
		public void UpdateTracking_BatchedTargets_DoNotShareGatheredEntries()
		{
			var registry = new VolumeRegistry();
			var instance = SphereInstance(Vector3.Zero, 1f);
			registry.Add(instance);
			registry.TrackTarget("first");
			registry.TrackTarget("second");

			var events = new TransitionLog();
			var samples = new[]
			{
				new VolumeTargetSample<string>("first", Vector3.Zero),
				new VolumeTargetSample<string>("second", new Vector3(10f, 0f, 0f)),
			};

			registry.UpdateTracking(samples, events);

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreEqual("first", events.Enters[0].Target);
			Assert.AreSame(instance, events.Enters[0].Instance);
			Assert.AreEqual(0, events.Exits.Count);

			// Reuse the warmed pool: no delayed exit or duplicate transition may leak
			// from the first target into the second target's membership state.
			registry.UpdateTracking(samples, events);

			Assert.AreEqual(1, events.Enters.Count);
			Assert.AreEqual(0, events.Exits.Count);
		}

		[Test]
		public void UpdateTracking_BatchedTargets_MatchIndependentOracle_All256Transitions()
		{
			for (int previousGlobalState = 0; previousGlobalState < 16; previousGlobalState++)
			for (int nextGlobalState = 0; nextGlobalState < 16; nextGlobalState++)
			{
				var registry = new VolumeRegistry();
				var left = SphereInstance(new Vector3(-0.5f, 0f, 0f), 1f);
				var right = SphereInstance(new Vector3(0.5f, 0f, 0f), 1f);
				registry.Add(left);
				registry.Add(right);
				registry.TrackTarget("a");
				registry.TrackTarget("b");

				Vector3 previousA = PositionForMembership(previousGlobalState & 3);
				Vector3 previousB = PositionForMembership((previousGlobalState >> 2) & 3);
				Vector3 nextA = PositionForMembership(nextGlobalState & 3);
				Vector3 nextB = PositionForMembership((nextGlobalState >> 2) & 3);

				var events = new TransitionLog();

				// Establish the complete prior state through isolated calls so the setup
				// cannot inherit another target's candidates.
				registry.UpdateTracking(Samples("a", previousA), events);
				registry.UpdateTracking(Samples("b", previousB), events);
				events.Clear();

				registry.UpdateTracking(
					new[]
					{
						new VolumeTargetSample<string>("a", nextA),
						new VolumeTargetSample<string>("b", nextB),
					},
					events);

				HashSet<IVolumeInstance> oldA = OracleMembership(previousA, left, right);
				HashSet<IVolumeInstance> oldB = OracleMembership(previousB, left, right);
				HashSet<IVolumeInstance> newA = OracleMembership(nextA, left, right);
				HashSet<IVolumeInstance> newB = OracleMembership(nextB, left, right);

				var expectedEnters = new HashSet<(string Target, IVolumeInstance Instance)>();
				var expectedExits = new HashSet<(string Target, IVolumeInstance Instance)>();
				AddTransitions(expectedEnters, "a", newA, oldA);
				AddTransitions(expectedEnters, "b", newB, oldB);
				AddTransitions(expectedExits, "a", oldA, newA);
				AddTransitions(expectedExits, "b", oldB, newB);

				string context = $"previous={previousGlobalState}, next={nextGlobalState}";
				AssertTransitions(events.Enters, expectedEnters, $"enters: {context}");
				AssertTransitions(events.Exits, expectedExits, $"exits: {context}");
			}
		}

		[Test]
		public void ConvexHull_ContainmentAgreesWithSignedDistanceAcrossBoundary()
		{
			var hull = UnitCube();
			var interior = new Vector3(0.99995f, 0f, 0f);
			var boundary = new Vector3(1f, 0f, 0f);
			var outsideBelowOldEpsilon = new Vector3(1.00005f, 0f, 0f);

			AssertSignedDistanceContainment(hull, interior);
			AssertSignedDistanceContainment(hull, boundary);
			AssertSignedDistanceContainment(hull, outsideBelowOldEpsilon);

			Assert.IsTrue(hull.ContainsPoint(interior));
			Assert.IsTrue(hull.ContainsPoint(boundary));
			Assert.AreEqual(0f, hull.SignedDistanceToPoint(boundary));
			Assert.AreEqual(0.00005f, hull.SignedDistanceToPoint(outsideBelowOldEpsilon), 1e-7f);
			Assert.Greater(hull.SignedDistanceToPoint(outsideBelowOldEpsilon), 0f);
			Assert.IsFalse(hull.ContainsPoint(outsideBelowOldEpsilon));
		}

		[Test]
		public void SingleChildComposites_PreserveHullContainmentAndSignedDistance()
		{
			var hull = UnitCube();
			var composites = new IVolume[]
			{
				new CompositeVolume(ECompositeOperation.Union, new IVolume[] { hull }),
				new CompositeVolume(ECompositeOperation.Intersection, new IVolume[] { hull }),
				new CompositeVolume(ECompositeOperation.Difference, new IVolume[] { hull }),
			};
			var points = new[]
			{
				new Vector3(0.99995f, 0f, 0f),
				new Vector3(1f, 0f, 0f),
				new Vector3(1.00005f, 0f, 0f),
			};

			foreach (IVolume composite in composites)
			foreach (Vector3 point in points)
			{
				Assert.AreEqual(hull.ContainsPoint(point), composite.ContainsPoint(point));
				Assert.AreEqual(
					hull.SignedDistanceToPoint(point),
					composite.SignedDistanceToPoint(point));
				AssertSignedDistanceContainment(composite, point);
			}
		}

		[Test]
		public void QueryAABB_CustomVolumeInstance_UsesInterfaceWorldToLocal()
		{
			var registry = new VolumeRegistry();
			var instance = new CustomTranslatedInstance();
			registry.Add(instance);

			var collected = new List<IVolumeInstance>();
			var visitor = new CollectVisitor { Results = collected };
			var query = AABB3.FromCenterRadius(new Vector3(10f, 0f, 0f), 0.25f);

			registry.QueryAABB(query, ref visitor);

			Assert.AreEqual(1, collected.Count);
			Assert.AreSame(instance, collected[0]);
		}

		private static ConvexHullVolume UnitCube()
		{
			return new ConvexHullVolume(
				new[]
				{
					new Vector4(1f, 0f, 0f, 1f),
					new Vector4(-1f, 0f, 0f, 1f),
					new Vector4(0f, 1f, 0f, 1f),
					new Vector4(0f, -1f, 0f, 1f),
					new Vector4(0f, 0f, 1f, 1f),
					new Vector4(0f, 0f, -1f, 1f),
				},
				new AABB3(new Vector3(-1f), new Vector3(1f)));
		}

		private static void AssertSignedDistanceContainment(IVolume volume, Vector3 point)
		{
			float signedDistance = volume.SignedDistanceToPoint(point);

			Assert.AreEqual(
				signedDistance <= 0f,
				volume.ContainsPoint(point),
				$"Containment/SDF disagreement at {point} for {volume.GetType().Name}");
		}

		private static VolumeInstance SphereInstance(Vector3 position, float radius)
		{
			return new VolumeInstance(
				new SphereVolume(Vector3.Zero, radius),
				null,
				0,
				position);
		}

		private static VolumeTargetSample<string>[] Samples(string target, Vector3 position)
		{
			return new[] { new VolumeTargetSample<string>(target, position) };
		}

		private static Vector3 PositionForMembership(int state)
		{
			switch (state)
			{
				case 0: // Neither volume.
					return new Vector3(5f, 0f, 0f);
				case 1: // Left only.
					return new Vector3(-0.75f, 0f, 0f);
				case 2: // Right only.
					return new Vector3(0.75f, 0f, 0f);
				default: // Both volumes.
					return Vector3.Zero;
			}
		}

		private static HashSet<IVolumeInstance> OracleMembership(
			Vector3 position,
			params IVolumeInstance[] instances)
		{
			var result = new HashSet<IVolumeInstance>();

			foreach (IVolumeInstance instance in instances)
				if (instance.ContainsPoint(position))
					result.Add(instance);

			return result;
		}

		private static void AddTransitions(
			HashSet<(string Target, IVolumeInstance Instance)> output,
			string target,
			HashSet<IVolumeInstance> included,
			HashSet<IVolumeInstance> excluded)
		{
			foreach (IVolumeInstance instance in included)
				if (!excluded.Contains(instance))
					output.Add((target, instance));
		}

		private static void AssertTransitions(
			List<(string Target, IVolumeInstance Instance)> actual,
			HashSet<(string Target, IVolumeInstance Instance)> expected,
			string message)
		{
			Assert.AreEqual(expected.Count, actual.Count, message);
			Assert.IsTrue(expected.SetEquals(actual), message);
		}

		private struct CollectVisitor : IVolumeQueryVisitor
		{
			public List<IVolumeInstance> Results;

			public bool Visit(IVolumeInstance instance)
			{
				Results.Add(instance);
				return true;
			}
		}

		private sealed class CustomTranslatedInstance : IVolumeInstance
		{
			public IVolume Shape { get; } = new SphereVolume(Vector3.Zero, 1f);

			public object Payload => null;

			public int Priority => 0;

			public Vector3 Position => new Vector3(10f, 0f, 0f);

			public Quaternion Rotation => Quaternion.Identity;

			public float Scale => 1f;

			public Vector3 WorldToLocal(Vector3 worldPoint)
			{
				return worldPoint - Position;
			}

			public Vector3 LocalToWorld(Vector3 localPoint)
			{
				return localPoint + Position;
			}

			public bool ContainsPoint(Vector3 worldPoint)
			{
				return Shape.ContainsPoint(WorldToLocal(worldPoint));
			}

			public float SignedDistanceToPoint(Vector3 worldPoint)
			{
				return Shape.SignedDistanceToPoint(WorldToLocal(worldPoint));
			}

			public AABB3 GetWorldBounds()
			{
				AABB3 local = Shape.Bounds;

				return new AABB3(local.Min + Position, local.Max + Position);
			}
		}

		private sealed class TransitionLog : IVolumeTrackingListener<string>
		{
			public readonly List<(string Target, IVolumeInstance Instance)> Enters
				= new List<(string, IVolumeInstance)>();

			public readonly List<(string Target, IVolumeInstance Instance)> Exits
				= new List<(string, IVolumeInstance)>();

			public void Clear()
			{
				Enters.Clear();
				Exits.Clear();
			}

			public void OnEnteredVolume(string target, IVolumeInstance instance)
			{
				Enters.Add((target, instance));
			}

			public void OnExitedVolume(string target, IVolumeInstance instance)
			{
				Exits.Add((target, instance));
			}
		}
	}
}
