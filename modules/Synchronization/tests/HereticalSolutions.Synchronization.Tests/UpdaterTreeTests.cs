using NUnit.Framework;

using HereticalSolutions.Synchronization.Time;

namespace HereticalSolutions.Synchronization.Tests
{
	/// <summary>
	/// Covers updater hierarchies: child updaters subscribed to parent updaters form
	/// composable time domains (scale composition, pause gating, fixed-step roots).
	/// </summary>
	[TestFixture]
	public class UpdaterTreeTests
	{
		private TimerTestHarness harness;

		[SetUp]
		public void Setup()
		{
			harness = new TimerTestHarness();
		}

		[Test]
		public void Tree_ParentAndChildScales_Compose()
		{
			var root = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"root",
					scalable: true,
					scale: 2f);

			var child = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"child",
					scalable: true,
					scale: 3f);

			root.Subscribe(
				child);

			var leaf = new DeltaRecorder(
				harness.SubscriptionFactory);

			child.Subscribe(
				leaf);

			root.Synchronize(
				0.5f);

			Assert.AreEqual(
				new[] { 3f },
				leaf.Deltas,
				"0.5 × parent scale 2 × child scale 3 = 3.0");
		}

		[Test]
		public void Tree_InactiveParent_GatesChild()
		{
			var root = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"root",
					togglable: true,
					active: false);

			var child = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"child");

			root.Subscribe(
				child);

			var leaf = new DeltaRecorder(
				harness.SubscriptionFactory);

			child.Subscribe(
				leaf);

			root.Synchronize(
				0.5f);

			Assert.IsEmpty(
				leaf.Deltas);

			Assert.AreEqual(
				0f,
				child.Accumulator.TimeElapsed,
				"A gated parent starves the child's accumulator");
		}

		[Test]
		public void Tree_InactiveChild_GatesOnlyThatBranch()
		{
			var root = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"root");

			var child = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"child",
					togglable: true,
					active: false);

			root.Subscribe(
				child);

			var siblingLeaf = new DeltaRecorder(
				harness.SubscriptionFactory);

			root.Subscribe(
				siblingLeaf);

			var childLeaf = new DeltaRecorder(
				harness.SubscriptionFactory);

			child.Subscribe(
				childLeaf);

			root.Synchronize(
				0.5f);

			Assert.AreEqual(
				new[] { 0.5f },
				siblingLeaf.Deltas,
				"Siblings of the gated branch still receive time");

			Assert.IsEmpty(
				childLeaf.Deltas);
		}

		[Test]
		public void Tree_FixedStepRoot_FeedsQuantizedStepsToChild()
		{
			var root = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"fixed root",
					hasFixedDelta: true,
					fixedDelta: 0.02f);

			var child = harness.TimeUpdaterFactory
				.BuildTimeUpdater(
					"child");

			root.Subscribe(
				child);

			var leaf = new DeltaRecorder(
				harness.SubscriptionFactory);

			child.Subscribe(
				leaf);

			root.Synchronize(
				0.05f);

			Assert.AreEqual(
				new[] { 0.02f, 0.02f },
				leaf.Deltas,
				"The child sees exactly the parent's quantized steps");
		}
	}
}
