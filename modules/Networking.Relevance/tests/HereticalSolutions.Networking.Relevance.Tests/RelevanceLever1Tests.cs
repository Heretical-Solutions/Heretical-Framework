using System;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// Lever 1 — sync-group gating: the engine drives the per-player interest
	/// registry from the consumer's relevance tiers, so a gated tier withholds the
	/// group-gated field from a player while an ungated field still flows.
	/// </summary>
	[TestFixture]
	public class RelevanceLever1Tests : RelevanceTestBase
	{
		[Test]
		public void TierChange_DrivesInterestRegistry_OnAndOff()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			var playerB = Fixture.GetPlayer(Fixture.ClientB);
			int idA = playerA.Id;

			// First evaluation: both players gated.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Gated);
			Assert.That(Fixture.PumpUntil(() =>
				!Fixture.Interest.IsInterested(playerA, canonical) &&
				!Fixture.Interest.IsInterested(playerB, canonical) &&
				Fixture.Interest.GetInterestCount(playerA) == 0 &&
				Fixture.Interest.GetInterestCount(playerB) == 0, 5.0), Is.True);

			// Tier change to visible for player B only: interest on for B, off for A.
			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Gated : TestTierRules.Normal);
			Assert.That(Fixture.PumpUntil(() =>
				Fixture.Interest.IsInterested(playerB, canonical) &&
				!Fixture.Interest.IsInterested(playerA, canonical) &&
				Fixture.Interest.GetInterestCount(playerB) == 1 &&
				Fixture.Interest.GetInterestCount(playerA) == 0, 5.0), Is.True);

			TestContext.WriteLine(
				"Lever 1 interest drive: a gated tier recorded no interest for either player; " +
				"switching player B to the visible tier recorded interest for B only (the declared " +
				"sync group is toggled per player from the tier).");
		}

		[Test]
		public void GatedTier_WithholdsGroupGatedField_UngroupedFieldStillFlows()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			var playerB = Fixture.GetPlayer(Fixture.ClientB);
			int idA = playerA.Id;

			// Player A gated, player B visible.
			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Gated : TestTierRules.Normal);

			// Wait until the engine has enforced the tiers (B interested) and both client probes exist.
			Assert.That(Fixture.PumpUntil(() =>
				Fixture.Interest.IsInterested(playerB, canonical) &&
				Fixture.GetClientProbe(Fixture.ClientA) != null &&
				Fixture.GetClientProbe(Fixture.ClientB) != null, 5.0), Is.True);

			var probeA = Fixture.GetClientProbe(Fixture.ClientA);
			var probeB = Fixture.GetClientProbe(Fixture.ClientB);
			int integrityA = probeA.IntegrityOnSyncCount;
			int scoreA = probeA.ScoreOnSyncCount;

			Fixture.SetProbeState(canonical, 13, 55f);
			bool deliveredB = Fixture.PumpUntil(() => probeB.Integrity.Value == 55f, 5.0);
			Fixture.PumpSeconds(0.3);

			Assert.That(deliveredB, Is.True, "The visible player must receive the group-gated field.");
			Assert.That(probeB.IntegrityOnSyncCount, Is.GreaterThan(0));
			Assert.That(probeA.Integrity.Value, Is.EqualTo(RelevanceFixture.InitialIntegrity),
				"The gated player's group-gated field must stay stale.");
			Assert.That(probeA.IntegrityOnSyncCount, Is.EqualTo(integrityA),
				"The gated player must receive no further group-gated updates.");

			// The ungrouped control field still flows to the gated player.
			Assert.That(Fixture.PumpUntil(() => probeA.Score.Value == 13, 5.0), Is.True,
				"The ungated field must still reach the gated player.");
			Assert.That(probeA.ScoreOnSyncCount, Is.GreaterThan(scoreA));

			TestContext.WriteLine(
				"Lever 1 field visibility: the gated player's sync-group1 integrity froze while its " +
				"ungrouped score kept flowing; the visible player received both — field visibility is " +
				"driven purely by the relevance tier through the interest registry.");
		}

		[Test]
		public void ReGatingConverges_GroupStateFollowsLatestTier()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			int idA = playerA.Id;

			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Normal : TestTierRules.Gated);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);

			// Flip A back to gated; the registry must converge to no interest.
			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Gated : TestTierRules.Normal);
			Assert.That(Fixture.PumpUntil(() => !Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);
			Assert.That(Fixture.Interest.GetInterestCount(playerA), Is.EqualTo(0));

			TestContext.WriteLine(
				"Lever 1 convergence: re-gating a player converges the interest registry back to no " +
				"recorded interest (the toggle is change-convergent, not latching).");
		}
	}
}