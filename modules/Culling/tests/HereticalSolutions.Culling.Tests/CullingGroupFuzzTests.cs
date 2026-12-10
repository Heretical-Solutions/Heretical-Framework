using System;
using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	[TestFixture]
	public class CullingGroupFuzzTests
	{
		/// <summary>
		/// Random movement fuzz: tracks an independent expected-state model
		/// and verifies no missed or duplicate transitions. Every event must
		/// flip the model's state (missed transition -> model and events
		/// disagree on the next event for that item; duplicate -> an event
		/// whose target state equals the model's current state).
		/// </summary>
		[Test]
		public void DeltaFuzz_NoMissedOrDuplicateTransitions()
		{
			for (int seed = 100; seed <= 102; seed++)
			{
				var rng = new Random(seed);

				var group = new CullingGroup($"fuzz-{seed}");

				var items = new List<TestCullable>();

				for (int i = 0; i < 50; i++)
				{
					var item = new TestCullable(
						new Vector3(
							NextRange(rng, -40f, 40f),
							NextRange(rng, -40f, 40f),
							NextRange(rng, -80f, 80f)),
						1f);

					items.Add(item);
					group.Add(item);
				}

				// Expected visibility per (item, viewId).
				var expected = new Dictionary<TestCullable, bool>[2];

				for (int v = 0; v < 2; v++)
				{
					expected[v] = new Dictionary<TestCullable, bool>();

					foreach (var item in items)
					{
						expected[v][item] = false;
					}
				}

				// Event validator: a legal event exactly inverts the model.
				group.ItemBecameVisible += delta =>
				{
					Assert.IsFalse(
						expected[delta.ViewId][delta.Item as TestCullable],
						$"seed {seed}: duplicate became-visible for item (already visible)");

					expected[delta.ViewId][delta.Item as TestCullable] = true;
				};

				group.ItemBecameHidden += delta =>
				{
					Assert.IsTrue(
						expected[delta.ViewId][delta.Item as TestCullable],
						$"seed {seed}: became-hidden for item that was not visible (missed earlier transition or duplicate)");

					expected[delta.ViewId][delta.Item as TestCullable] = false;
				};

				for (int step = 0; step < 40; step++)
				{
					// Randomly move a few items (teleports stress both
					// directions of the state machine).
					int moves = rng.Next(1, 6);

					for (int m = 0; m < moves; m++)
					{
						var item = items[rng.Next(items.Count)];

						item.Box = HereticalSolutions.SpacePartitioning.AABB3.FromCenterRadius(
							new Vector3(
								NextRange(rng, -40f, 40f),
								NextRange(rng, -40f, 40f),
								NextRange(rng, -80f, 80f)),
							NextRange(rng, 0.5f, 2f));
					}

					CullingView view0 = PerspectiveView(
						Vector3.Zero,
						yawDegrees: NextRange(rng, -30f, 30f));

					CullingView view1 = PerspectiveView(
						Vector3.Zero,
						yawDegrees: 180f + NextRange(rng, -30f, 30f));

					group.Update(in view0, 0);
					group.Update(in view1, 1);

					// Cross-check the model against brute force AFTER the
					// updates (catches missed transitions that never emit).
					for (int v = 0; v < 2; v++)
					{
						CullingView view = v == 0 ? view0 : view1;

						foreach (var item in items)
						{
							bool bruteVisible =
								BruteForce(in view, item) != ECullClassification.Culled;

							Assert.AreEqual(
								bruteVisible,
								expected[v][item],
								$"seed {seed} step {step} view {v}: model state mismatch (missed transition)");
						}
					}
				}

				// Removal fuzz: remove half the items; visible removals must
				// have emitted hidden events (validated by the model).
				for (int i = 0; i < 25; i++)
				{
					group.Remove(items[i]);
				}

				foreach (var item in items)
				{
					for (int v = 0; v < 2; v++)
					{
						Assert.IsFalse(
							expected[v][item] && group.Contains(item) == false,
							$"seed {seed}: removed item still marked visible (missed removal delta)");
					}
				}
			}
		}

		[Test]
		public void Clear_AfterUpdates_ResetsAllState()
		{
			var rng = new Random(200);

			var group = new CullingGroup("fuzz-clear");

			var items = RandomItems(rng, 40, 30f, new[] { ulong.MaxValue }, new[] { float.PositiveInfinity });

			foreach (var item in items)
			{
				group.Add(item);
			}

			CullingView view = PerspectiveView(Vector3.Zero);

			group.Update(in view, 0);

			group.Clear();

			Assert.AreEqual(0, group.Count);

			foreach (var item in items)
			{
				Assert.IsFalse(group.IsVisible(item, 0));
			}

			// Re-adding and re-updating behaves like a fresh group.
			var readded = items[0];
			group.Add(readded);

			int visibleCount = group.Update(in view, 0);

			bool bruteVisible = BruteForce(in view, readded) != ECullClassification.Culled;

			Assert.AreEqual(bruteVisible ? 1 : 0, visibleCount);
			Assert.AreEqual(bruteVisible, group.IsVisible(readded, 0));
		}
	}
}
