using System;

using NUnit.Framework;

using HereticalSolutions.Synchronization.Time;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers <see cref="TimeUpdater"/>: pass-through, scale, toggle, negative clamp,
	/// epsilon gate, accumulator advance, fixed-step quantization, the bounded
	/// emission cap with both overflow policies, and the subscriber contract.
	/// </summary>
	[TestFixture]
	public class TimeUpdaterTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void Synchronize_PassThrough_PublishesDelta()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"root");

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.5f);

			Assert.AreEqual(
				new[] { 0.5f },
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_Scalable_AppliesScale()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"scaled",
					scalable: true,
					scale: 2f);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.5f);

			Assert.AreEqual(
				new[] { 1f },
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_NotScalable_IgnoresScale()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"unscaled",
					scalable: false,
					scale: 5f);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.5f);

			Assert.AreEqual(
				new[] { 0.5f },
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_Inactive_GatesEverything()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"gated",
					togglable: true,
					active: false);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.5f);

			Assert.IsEmpty(
				recorder.Deltas);

			Assert.AreEqual(
				0f,
				updater.Accumulator.TimeElapsed,
				"The accumulator must not advance while gated");
		}

		[Test]
		public void Synchronize_NegativeDelta_ClampedByDefault()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"clamped");

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				-1f);

			Assert.IsEmpty(
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_NegativeDeltaAllowed_PassesThrough()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"negative",
					canHaveNegativeDelta: true);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				-1f);

			Assert.AreEqual(
				new[] { -1f },
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_SubEpsilonDelta_IsGated()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"epsilon");

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.00001f);

			Assert.IsEmpty(
				recorder.Deltas);
		}

		[Test]
		public void Synchronize_AdvancesAccumulator()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"accumulating");

			updater.Synchronize(
				0.5f);

			updater.Synchronize(
				0.25f);

			Assert.AreEqual(
				0.75f,
				updater.Accumulator.TimeElapsed,
				0.0001f);
		}

		[Test]
		public void FixedDelta_QuantizesEmissions()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"fixed",
					hasFixedDelta: true,
					fixedDelta: 0.02f);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				0.05f);

			Assert.AreEqual(
				new[] { 0.02f, 0.02f },
				recorder.Deltas);

			updater.Synchronize(
				0.05f);

			Assert.AreEqual(
				5,
				recorder.Deltas.Count,
				"0.1s total at 0.02 fixed delta must emit exactly 5 steps");
		}

		[Test]
		public void FixedDelta_CapDiscard_LimitsEmissionsAndDropsRemainder()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"capped",
					hasFixedDelta: true,
					fixedDelta: 0.02f,
					maxEmissionsPerSync: 8,
					overflowPolicy: EFixedDeltaOverflowPolicy.DiscardRemainder);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				1.0f);

			Assert.AreEqual(
				8,
				recorder.Deltas.Count,
				"Ruling 2026-08-02: fixed-step emission is bounded by default");

			recorder.Clear();

			updater.Synchronize(
				0.02f);

			Assert.AreEqual(
				1,
				recorder.Deltas.Count,
				"The overflow remainder must be discarded — no catch-up debt");
		}

		[Test]
		public void FixedDelta_CapPreserve_LimitsEmissionsAndKeepsRemainder()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"capped",
					hasFixedDelta: true,
					fixedDelta: 0.02f,
					maxEmissionsPerSync: 8,
					overflowPolicy: EFixedDeltaOverflowPolicy.PreserveRemainder);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				1.0f);

			Assert.AreEqual(
				8,
				recorder.Deltas.Count);

			recorder.Clear();

			updater.Synchronize(
				0.02f);

			Assert.AreEqual(
				8,
				recorder.Deltas.Count,
				"The preserved remainder (0.84 + 0.02) still exceeds the cap");
		}

		[Test]
		public void FixedDelta_UnboundedWhenCapDisabled()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"unbounded",
					hasFixedDelta: true,
					fixedDelta: 0.02f,
					maxEmissionsPerSync: 0);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				1.0f);

			Assert.AreEqual(
				50,
				recorder.Deltas.Count,
				"MaxEmissionsPerSync <= 0 restores V1 unbounded behavior");
		}

		[Test]
		public void FixedDelta_NegativeDelta_PublishesNegativeSteps()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"negative fixed",
					hasFixedDelta: true,
					fixedDelta: 0.02f,
					canHaveNegativeDelta: true);

			var recorder = new DeltaRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize(
				-0.05f);

			Assert.AreEqual(
				new[] { -0.02f, -0.02f },
				recorder.Deltas);
		}

		[Test]
		public void Subscribe_NonSubscriber_ThrowsArgumentException()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"contract");

			Assert.Throws<ArgumentException>(
				() => updater.Subscribe(
					new PlainSynchronizable()));
		}

		#region TickUpdater

		[Test]
		public void TickUpdater_Synchronize_PublishesAndAdvancesAccumulator()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTickUpdater(
					"tick root");

			var recorder = new TickRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize();

			updater.Synchronize();

			Assert.AreEqual(
				2,
				recorder.Count);

			Assert.AreEqual(
				2u,
				updater.Accumulator.TicksElapsed);
		}

		[Test]
		public void TickUpdater_Inactive_GatesEverything()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTickUpdater(
					"tick gated",
					togglable: true,
					active: false);

			var recorder = new TickRecorder(
				harness.SubscriptionFactory);

			updater.Subscribe(
				recorder);

			updater.Synchronize();

			Assert.AreEqual(
				0,
				recorder.Count);

			Assert.AreEqual(
				0u,
				updater.Accumulator.TicksElapsed);
		}

		[Test]
		public void TickUpdater_Subscribe_NonSubscriber_ThrowsArgumentException()
		{
			var updater = harness.TimeUpdaterFactory
				.BuildTickUpdater(
					"tick contract");

			Assert.Throws<ArgumentException>(
				() => updater.Subscribe(
					new PlainTickSynchronizable()));
		}

		private class PlainTickSynchronizable
			: ISynchronizable
		{
			public void Synchronize() { }
		}

		#endregion
	}
}
