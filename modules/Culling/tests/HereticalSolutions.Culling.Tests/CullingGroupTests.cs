using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	[TestFixture]
	public class CullingGroupTests
	{
		private sealed class EventLog
		{
			public readonly List<CullingGroupDelta> Visible = new List<CullingGroupDelta>();
			public readonly List<CullingGroupDelta> Hidden = new List<CullingGroupDelta>();

			public void Attach(ICullingGroup group)
			{
				group.ItemBecameVisible += d => Visible.Add(d);
				group.ItemBecameHidden += d => Hidden.Add(d);
			}
		}

		private static CullingView FrontView(float far = 100f)
		{
			return PerspectiveView(Vector3.Zero, far: far);
		}

		[Test]
		public void FirstUpdate_EmitsBecameVisible_OnlyForMatchingItems()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			var behind = new TestCullable(new Vector3(0f, 0f, 10f), 1f);

			group.Add(inside);
			group.Add(behind);

			CullingView view = FrontView();

			int visibleCount = group.Update(in view);

			Assert.AreEqual(1, visibleCount);
			Assert.AreEqual(1, log.Visible.Count);
			Assert.AreSame(inside, log.Visible[0].Item);
			Assert.IsTrue(log.Visible[0].IsVisible);
			Assert.AreEqual(0, log.Visible[0].ViewId);
			Assert.AreEqual(0, log.Hidden.Count);
		}

		[Test]
		public void RepeatedUpdate_NoChange_NoEvents()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			group.Add(inside);

			CullingView view = FrontView();

			group.Update(in view);
			group.Update(in view);
			group.Update(in view);

			Assert.AreEqual(1, log.Visible.Count);
			Assert.AreEqual(0, log.Hidden.Count);
		}

		[Test]
		public void MoveOutOfView_EmitsBecameHidden()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			group.Add(item);

			CullingView view = FrontView();

			group.Update(in view);
			Assert.AreEqual(1, log.Visible.Count);

			item.Box = SpacePartitioningAABB(new Vector3(0f, 0f, 50f), 1f);

			group.Update(in view);

			Assert.AreEqual(1, log.Hidden.Count);
			Assert.AreSame(item, log.Hidden[0].Item);
			Assert.IsFalse(log.Hidden[0].IsVisible);
			Assert.IsFalse(group.IsVisible(item, 0));
		}

		[Test]
		public void MoveBackIntoView_EmitsBecameVisible_Once()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var item = new TestCullable(new Vector3(0f, 0f, 50f), 1f);
			group.Add(item);

			CullingView view = FrontView();

			group.Update(in view);
			Assert.AreEqual(0, log.Visible.Count);

			item.Box = SpacePartitioningAABB(new Vector3(0f, 0f, -10f), 1f);

			group.Update(in view);
			Assert.AreEqual(1, log.Visible.Count);

			group.Update(in view);
			Assert.AreEqual(1, log.Visible.Count, "duplicate became-visible emitted");
		}

		[Test]
		public void RemoveWhileVisible_EmitsBecameHidden()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			group.Add(item);

			CullingView view = FrontView();

			group.Update(in view);
			Assert.AreEqual(1, log.Visible.Count);

			bool removed = group.Remove(item);

			Assert.IsTrue(removed);
			Assert.AreEqual(1, log.Hidden.Count);
			Assert.AreSame(item, log.Hidden[0].Item);
			Assert.IsFalse(group.Contains(item));
		}

		[Test]
		public void RemoveWhileHidden_EmitsNoEvent()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var item = new TestCullable(new Vector3(0f, 0f, 50f), 1f);
			group.Add(item);

			CullingView view = FrontView();

			group.Update(in view);

			group.Remove(item);

			Assert.AreEqual(0, log.Hidden.Count);
			Assert.AreEqual(0, log.Visible.Count);
		}

		[Test]
		public void Clear_EmitsHiddenForVisibleMembers()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			var behind = new TestCullable(new Vector3(0f, 0f, 50f), 1f);

			group.Add(inside);
			group.Add(behind);

			CullingView view = FrontView();

			group.Update(in view);

			group.Clear();

			Assert.AreEqual(0, group.Count);
			Assert.AreEqual(1, log.Hidden.Count);
			Assert.AreSame(inside, log.Hidden[0].Item);
		}

		[Test]
		public void PerViewState_IsIndependent()
		{
			var group = new CullingGroup("g");
			var log = new EventLog();
			log.Attach(group);

			var front = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			var back = new TestCullable(new Vector3(0f, 0f, 10f), 1f);

			group.Add(front);
			group.Add(back);

			// View 0 looks forward (-Z), view 1 looks backward (yaw 180°).
			CullingView frontView = PerspectiveView(Vector3.Zero);
			CullingView backView = PerspectiveView(Vector3.Zero, yawDegrees: 180f);

			group.Update(in frontView, 0);
			group.Update(in backView, 1);

			Assert.IsTrue(group.IsVisible(front, 0));
			Assert.IsFalse(group.IsVisible(back, 0));
			Assert.IsFalse(group.IsVisible(front, 1));
			Assert.IsTrue(group.IsVisible(back, 1));

			Assert.AreEqual(1, CountForView(log.Visible, 0));
			Assert.AreEqual(1, CountForView(log.Visible, 1));
			Assert.AreEqual(0, log.Hidden.Count);
		}

		[Test]
		public void Update_ReturnsVisibleCount()
		{
			var group = new CullingGroup("g");

			group.Add(new TestCullable(new Vector3(0f, 0f, -10f), 1f));
			group.Add(new TestCullable(new Vector3(0f, 0f, -12f), 1f));
			group.Add(new TestCullable(new Vector3(0f, 0f, 50f), 1f));

			CullingView view = FrontView();

			Assert.AreEqual(2, group.Update(in view));
		}

		private static int CountForView(List<CullingGroupDelta> deltas, int viewId)
		{
			int count = 0;

			foreach (var d in deltas)
			{
				if (d.ViewId == viewId)
				{
					count++;
				}
			}

			return count;
		}

		private static HereticalSolutions.SpacePartitioning.AABB3 SpacePartitioningAABB(
			Vector3 center, float radius)
		{
			return HereticalSolutions.SpacePartitioning.AABB3.FromCenterRadius(center, radius);
		}
	}
}
