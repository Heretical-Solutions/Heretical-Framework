using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

using NUnit.Framework;

namespace HereticalSolutions.Volumes.Tests
{
	/// <summary>
	/// Registry queries verified against a brute-force linear-scan oracle.
	/// </summary>
	[TestFixture]
	public class VolumeRegistryTests
	{
		private VolumeRegistry registry;

		[SetUp]
		public void SetUp()
		{
			registry = new VolumeRegistry();
		}

		[Test]
		public void Add_Remove_Update_Count_AndMembership()
		{
			var instance = SphereInstance(new Vector3(0f), 1f);

			registry.Add(instance);

			Assert.AreEqual(1, registry.Count);
			Assert.IsTrue(registry.Contains(instance));

			// Move the instance far away and re-index.
			instance.Position = new Vector3(50f, 0f, 0f);

			Assert.IsTrue(registry.Update(instance));

			registry.Remove(instance);

			Assert.AreEqual(0, registry.Count);
			Assert.IsFalse(registry.Contains(instance));
			Assert.IsFalse(registry.Remove(instance));
		}

		[Test]
		public void Add_Duplicate_Throws()
		{
			var instance = SphereInstance(Vector3.Zero, 1f);

			registry.Add(instance);

			Assert.Throws<InvalidOperationException>(() => registry.Add(instance));
		}

		[Test]
		public void QueryPoint_MatchesLinearScanOracle_Seeded()
		{
			var random = new Random(2024);

			var instances = new List<VolumeInstance>();

			for (int i = 0; i < 40; i++)
			{
				instances.Add(SphereInstance(
					RandomPoint(random, 10f),
					0.5f + (float)random.NextDouble() * 1.5f,
					priority: i % 5));

				registry.Add(instances[i]);
			}

			var collected = new List<IVolumeInstance>();
			var visitor = new CollectVisitor { Results = collected };

			for (int q = 0; q < 100; q++)
			{
				Vector3 point = RandomPoint(random, 12f);

				collected.Clear();

				registry.QueryPoint(point, ref visitor);

				// Oracle: linear scan.
				int expectedCount = 0;

				foreach (var instance in instances)
					if (instance.ContainsPoint(point))
						expectedCount++;

				Assert.AreEqual(expectedCount, collected.Count, $"query {q} at {point}");

				foreach (var instance in instances)
					if (instance.ContainsPoint(point))
						Assert.IsTrue(collected.Contains(instance), $"query {q} missing instance");
			}
		}

		[Test]
		public void QueryPoint_DeliversPriorityOrder_DescendingStable()
		{
			// All three contain the origin; priorities 1, 3, 2 (two with priority 3 to
			// check stability via registration order).
			var low = SphereInstance(Vector3.Zero, 2f, priority: 1);
			var highA = SphereInstance(Vector3.Zero, 2f, priority: 3);
			var highB = SphereInstance(Vector3.Zero, 2f, priority: 3);
			var mid = SphereInstance(Vector3.Zero, 2f, priority: 2);

			registry.Add(low);
			registry.Add(highA);
			registry.Add(highB);
			registry.Add(mid);

			var collected = new List<IVolumeInstance>();
			var visitor = new CollectVisitor { Results = collected };

			registry.QueryPoint(Vector3.Zero, ref visitor);

			Assert.AreEqual(4, collected.Count);
			Assert.AreSame(highA, collected[0]);
			Assert.AreSame(highB, collected[1]);
			Assert.AreSame(mid, collected[2]);
			Assert.AreSame(low, collected[3]);
		}

		[Test]
		public void QueryAABB_MatchesLinearScanOracle_Seeded()
		{
			var random = new Random(555);

			var instances = new List<VolumeInstance>();

			for (int i = 0; i < 30; i++)
			{
				instances.Add(SphereInstance(
					RandomPoint(random, 8f),
					0.5f + (float)random.NextDouble()));

				registry.Add(instances[i]);
			}

			var collected = new List<IVolumeInstance>();
			var visitor = new CollectVisitor { Results = collected };

			for (int q = 0; q < 60; q++)
			{
				var box = AABB3.FromCenterRadius(
					RandomPoint(random, 8f),
					0.25f + (float)random.NextDouble());

				collected.Clear();

				registry.QueryAABB(box, ref visitor);

				foreach (var instance in instances)
				{
					bool oracle = instance.ClassifyWorldAABB(box) != EVolumeClassification.Outside;

					Assert.AreEqual(
						oracle,
						collected.Contains(instance),
						$"query {q}: instance at {instance.Position}");
				}
			}
		}

		[Test]
		public void Query_ReflectedInMovedInstance_AfterUpdate()
		{
			var instance = SphereInstance(Vector3.Zero, 1f);

			registry.Add(instance);

			var collected = new List<IVolumeInstance>();
			var visitor = new CollectVisitor { Results = collected };

			registry.QueryPoint(new Vector3(20f, 0f, 0f), ref visitor);
			Assert.AreEqual(0, collected.Count);

			instance.Position = new Vector3(20f, 0f, 0f);
			registry.Update(instance);

			registry.QueryPoint(new Vector3(20f, 0f, 0f), ref visitor);
			Assert.AreEqual(1, collected.Count);
			Assert.AreSame(instance, collected[0]);
		}

		[Test]
		public void EarlyOut_StopsVisits()
		{
			registry.Add(SphereInstance(Vector3.Zero, 1f, priority: 5));
			registry.Add(SphereInstance(Vector3.Zero, 1f, priority: 4));
			registry.Add(SphereInstance(Vector3.Zero, 1f, priority: 3));

			var collected = new List<IVolumeInstance>();
			var visitor = new EarlyOutVisitor { Results = collected, Limit = 2 };

			registry.QueryPoint(Vector3.Zero, ref visitor);

			Assert.AreEqual(2, collected.Count);
		}

		private static VolumeInstance SphereInstance(Vector3 position, float radius, int priority = 0)
		{
			return new VolumeInstance(
				new SphereVolume(Vector3.Zero, radius),
				null,
				priority,
				position);
		}

		private static Vector3 RandomPoint(Random random, float extent)
		{
			return new Vector3(
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent,
				((float)random.NextDouble() * 2f - 1f) * extent);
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

		private struct EarlyOutVisitor : IVolumeQueryVisitor
		{
			public List<IVolumeInstance> Results;
			public int Limit;

			public bool Visit(IVolumeInstance instance)
			{
				Results.Add(instance);
				return Results.Count < Limit;
			}
		}
	}
}
