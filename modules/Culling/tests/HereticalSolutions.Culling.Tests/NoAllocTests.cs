using System;
using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	/// <summary>
	/// GC-alloc-free gate: after warmup (internal stacks/buffers grown),
	/// repeated culls and group updates must allocate zero managed bytes.
	/// </summary>
	[TestFixture]
	public class NoAllocTests
	{
		private const int ITEM_COUNT = 512;
		private const int WARMUP_ITERATIONS = 20;
		private const int MEASURED_ITERATIONS = 500;

		private static readonly ulong[] MASK_PALETTE = { 1UL, 2UL, 4UL, ulong.MaxValue };
		private static readonly float[] DISTANCE_PALETTE = { float.PositiveInfinity, 50f };

		private static List<ICullable> MakeWorld(int seed)
		{
			return RandomItems(new Random(seed), ITEM_COUNT, 60f, MASK_PALETTE, DISTANCE_PALETTE)
				.ConvertAll(item => (ICullable)item);
		}

		[Test]
		public void LinearCull_AllocatesNothing_AfterWarmup()
		{
			List<ICullable> items = MakeWorld(1);
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 80f);
			var culler = FrustumCuller.Instance;

			var visitor = new CountingVisitor();

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				culler.Cull(in view, items, ref visitor);
			}

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				culler.Cull(in view, items, ref visitor);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(0L, allocated);
			Assert.AreEqual(ITEM_COUNT, visitor.Total / (WARMUP_ITERATIONS + MEASURED_ITERATIONS));
		}

		[Test]
		public void OctreeCull_AllocatesNothing_AfterWarmup()
		{
			List<ICullable> items = MakeWorld(2);
			var octree = BuildOctree(items);
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 80f);
			var culler = FrustumCuller.Instance;

			var visitor = new CountingVisitor();

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				culler.Cull(in view, octree, ref visitor);
			}

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				culler.Cull(in view, octree, ref visitor);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(0L, allocated);
			Assert.Greater(visitor.Total, 0);
		}

		[Test]
		public void StaticBVHCull_AllocatesNothing_AfterWarmup()
		{
			List<ICullable> items = MakeWorld(3);
			var bvh = BuildBVH(items);
			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 80f);
			var culler = FrustumCuller.Instance;

			var visitor = new CountingVisitor();

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				culler.Cull(in view, bvh, ref visitor);
			}

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				culler.Cull(in view, bvh, ref visitor);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(0L, allocated);
			Assert.Greater(visitor.Total, 0);
		}

		[Test]
		public void CullingGroupUpdate_AllocatesNothing_AfterWarmup()
		{
			List<ICullable> items = MakeWorld(4);

			var group = new CullingGroup("noalloc");

			foreach (var item in items)
			{
				group.Add(item);
			}

			CullingView view = PerspectiveView(Vector3.Zero, maxDistance: 80f);

			for (int i = 0; i < WARMUP_ITERATIONS; i++)
			{
				group.Update(in view, 0);
			}

			long before = GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MEASURED_ITERATIONS; i++)
			{
				group.Update(in view, 0);
			}

			long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

			Assert.AreEqual(0L, allocated);
		}
	}
}
