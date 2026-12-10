using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// Global ↔ presentation resolution across rebases, plus the
	/// <see cref="RebaseEvent"/> facade.
	/// </summary>
	[TestFixture]
	public class TwoSpaceTests
	{
		[Test]
		public void ToPresentation_AtZeroOffset_IsIdentity()
		{
			var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());

			var global = new GlobalPosition(10f, -20f, 30f);

			Assert.AreEqual(
				new Vector3(10f, -20f, 30f),
				provider.ToPresentation(global));

			Assert.AreEqual(global, provider.ToGlobal(new Vector3(10f, -20f, 30f)));
		}

		[Test]
		public void RoundTrip_WithOffset_ReturnsOriginal()
		{
			var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());

			provider.ForceRebase(new Vector3(500f, -250f, 100f));

			var global = new GlobalPosition(512.5f, -260.25f, 133.75f);

			Vector3 presentation = provider.ToPresentation(global);

			Assert.AreEqual(new Vector3(12.5f, -10.25f, 33.75f), presentation);

			GlobalPosition roundTripped = provider.ToGlobal(presentation);

			Assert.AreEqual(global, roundTripped);
		}

		[Test]
		public void GlobalPosition_OfTrackedPoint_IsStableAcrossRebases()
		{
			var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());

			var global = new GlobalPosition(0f, 0f, 5000.5f);

			provider.ForceRebase(new Vector3(0f, 0f, 2000f));
			provider.ForceRebase(new Vector3(0f, 0f, 4000f));
			provider.ForceRebase(new Vector3(0f, 0f, 5001f));

			Vector3 presentation = provider.ToPresentation(global);

			Assert.AreEqual(global, provider.ToGlobal(presentation));

			Assert.AreEqual(new Vector3(0f, 0f, -0.5f), presentation);
		}

		[Test]
		public void Delta_AppliedToPresentation_KeepsGlobalPosition()
		{
			var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());

			// A presentation-space object sitting at p before the rebase.
			Vector3 before = new Vector3(5f, 0f, 95f);

			GlobalPosition globalBefore = provider.ToGlobal(before);

			provider.Tick(new Vector3(0f, 0f, 150f), 1f);

			// The Apply phase moves the object by -Delta (offset 0 → 150).
			Vector3 after = before - new Vector3(0f, 0f, 150f);

			GlobalPosition globalAfter = provider.ToGlobal(after);

			Assert.AreEqual(globalBefore, globalAfter);
		}

		[Test]
		public void RepeatedRebases_PresentationMagnitudeShrinks()
		{
			var provider = new WorldOffsetProvider(new ThresholdRebasePolicy());

			provider.ForceRebase(new Vector3(0f, 0f, 4000f));

			var pivot = new GlobalPosition(0f, 0f, 4100.4f);

			float before = provider.ToPresentation(pivot).Length();

			provider.Tick(provider.ToPresentation(pivot), 1f);

			float after = provider.ToPresentation(pivot).Length();

			Assert.Less(after, before);
			Assert.LessOrEqual(after, 0.5f + 1e-3f);
		}

		[Test]
		public void RebaseEvent_ForwardsHandlerExceptions()
		{
			var rebaseEvent = new RebaseEvent(new ThresholdRebasePolicy());

			var bad = new ThrowingHandler();

			rebaseEvent.Registry.Register(bad);

			int reported = 0;

			rebaseEvent.HandlerException += (handler, phase, exception) =>
			{
				Assert.AreSame(bad, handler);
				reported++;
			};

			bool rebased = rebaseEvent.Provider.Tick(new Vector3(0f, 0f, 200f), 1f);

			Assert.IsTrue(rebased);
			Assert.AreEqual(3, reported);
		}
	}
}
