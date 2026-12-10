using System;

using NUnit.Framework;

namespace HereticalSolutions.ObjectPools.Tests
{
	/// <summary>
	/// Policy engine: growth resolution, builder validation, drain behaviour,
	/// shrink evaluation.
	/// </summary>
	public class PolicyEngineTests
	{
		#region Growth resolution

		[Test]
		public void GrowthResolver_AddOne()
		{
			var rule = GrowthRule.AddOne();

			Assert.AreEqual(1, GrowthResolver.Resolve(rule, 8, null));
		}

		[Test]
		public void GrowthResolver_Fixed()
		{
			var rule = GrowthRule.Fixed(5);

			Assert.AreEqual(5, GrowthResolver.Resolve(rule, 8, null));
		}

		[Test]
		public void GrowthResolver_Double()
		{
			var rule = GrowthRule.Double();

			Assert.AreEqual(8, GrowthResolver.Resolve(rule, 8, null));
		}

		[Test]
		public void GrowthResolver_Double_FromZero_YieldsOne()
		{
			var rule = GrowthRule.Double();

			Assert.AreEqual(1, GrowthResolver.Resolve(rule, 0, null));
		}

		[Test]
		public void GrowthResolver_ScaleBy()
		{
			var rule = GrowthRule.ScaleBy(1.5f);

			// 8 * 1.5 = 12 → +4.
			Assert.AreEqual(4, GrowthResolver.Resolve(rule, 8, null));
		}

		[Test]
		public void GrowthResolver_ClampedAtMaxCapacity()
		{
			var rule = GrowthRule.Fixed(10);

			// Only 3 headroom.
			Assert.AreEqual(3, GrowthResolver.Resolve(rule, 7, 10));
		}

		#endregion

		#region Builder validation

		[Test]
		public void Builder_WaitOnSyncPool_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build(isAsync: false, isLease: false));
		}

		[Test]
		public void Builder_WaitOnAsyncPool_Succeeds()
		{
			var builder = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.WAIT);

			Assert.DoesNotThrow(
				() => builder.Build(isAsync: true, isLease: false));
		}

		[Test]
		public void Builder_RecycleOnNonLease_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.RECYCLE_OLDEST);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build(isAsync: false, isLease: false));
		}

		[Test]
		public void Builder_RecycleOnLease_Succeeds()
		{
			var builder = new PoolPolicyBuilder()
				.WithDrainResponse(EDrainResponse.RECYCLE_OLDEST);

			Assert.DoesNotThrow(
				() => builder.Build(isAsync: false, isLease: true));
		}

		[Test]
		public void Builder_MinCapacityAboveInitial_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(4))
				.WithMinCapacity(8);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build());
		}

		[Test]
		public void Builder_MaxCapacityBelowMin_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(8))
				.WithMinCapacity(4)
				.WithMaxCapacity(2);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build());
		}

		[Test]
		public void Builder_OnMaxCapacityExpand_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.OnMaxCapacity(EDrainResponse.EXPAND);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build());
		}

		[Test]
		public void Builder_ScaleByBelowOne_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithGrowth(GrowthRule.ScaleBy(0.5f));

			Assert.Throws<PoolPolicyException>(
				() => builder.Build());
		}

		[Test]
		public void Builder_PushRatioOutOfRange_Throws()
		{
			var builder = new PoolPolicyBuilder()
				.WithShrinkOnPushRatio(1.5f, EShrinkAmount.DOWN_TO_MIN);

			Assert.Throws<PoolPolicyException>(
				() => builder.Build());
		}

		#endregion

		#region Shrink evaluation

		[Test]
		public void ShrinkEvaluator_PushRatio_TriggersAboveRatio()
		{
			var policy = new PoolPolicyBuilder()
				.WithShrinkOnPushRatio(0.5f, EShrinkAmount.DOWN_TO_MIN)
				.Build();

			// 6 available of 8 = 0.75 > 0.5 → shrink.
			Assert.IsTrue(ShrinkEvaluator.ShouldShrinkOnPush(policy, 6, 8));

			// 4 of 8 = 0.5, not > 0.5 → no shrink.
			Assert.IsFalse(ShrinkEvaluator.ShouldShrinkOnPush(policy, 4, 8));
		}

		[Test]
		public void ShrinkEvaluator_DownToMin_RespectsFloor()
		{
			var policy = new PoolPolicyBuilder()
				.WithInitialPopulation(AllocationAmount.Fixed(4))
				.WithMinCapacity(4)
				.WithShrinkOnPushRatio(0.1f, EShrinkAmount.DOWN_TO_MIN)
				.Build();

			// Capacity 8, min 4 → evict at most 4, but only 6 available.
			int evict = ShrinkEvaluator.ResolveEvictionCount(policy, 6, 8);

			Assert.AreEqual(4, evict);
		}

		[Test]
		public void ShrinkEvaluator_NeverEvictsMoreThanAvailable()
		{
			var policy = new PoolPolicyBuilder()
				.WithMinCapacity(0)
				.WithShrinkOnPushRatio(0.1f, EShrinkAmount.DOWN_TO_MIN)
				.Build();

			// Only 2 available even though capacity is 8.
			int evict = ShrinkEvaluator.ResolveEvictionCount(policy, 2, 8);

			Assert.AreEqual(2, evict);
		}

		#endregion
	}
}
