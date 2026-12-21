using System;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// The policy seam, consumer-agnosticism, and tick alignment: the consumer's
	/// <see cref="IRelevancePolicy"/> is the single relevance decision point (the
	/// engine calls it per tracked pair per evaluation and never computes relevance
	/// itself), the engine carries no spatial assumptions (a non-spatial importance
	/// tag drives the levers), and enforcement runs on the declared tick cadence
	/// with no parallel scheduling.
	/// </summary>
	[TestFixture]
	public class RelevancePolicyTests : RelevanceTestBase
	{
		[Test]
		public void PolicyIsSingleDecisionPoint_CalledPerPairPerEvaluation()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			SpawnTrackedProbe(service);

			// No driver step has run: the engine has not evaluated.
			Assert.That(policy.CallCount, Is.EqualTo(0), "No evaluation may run outside the tick cadence.");

			Fixture.StepOnce();
			Assert.That(policy.CallCount, Is.EqualTo(2),
				"One evaluation must call the policy once per tracked (player, entity) pair (2 players x 1 probe).");

			Fixture.StepOnce();
			Assert.That(policy.CallCount, Is.EqualTo(4),
				"Each evaluation must add exactly one policy call per tracked pair.");

			TestContext.WriteLine(
				"Policy seam + tick alignment: the engine called the consumer policy exactly twice per " +
				"evaluation (one per tracked player-entity pair) and zero times outside the tick cadence.");
		}

		[Test]
		public void PolicyReturnDrivesLever_EngineNeverComputesRelevance()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			int idA = playerA.Id;

			// The policy decides: gated for A.
			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Gated : TestTierRules.Normal);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical) == false
				&& Fixture.Interest.IsInterested(Fixture.GetPlayer(Fixture.ClientB), canonical), 5.0), Is.True);

			// Flipping the policy's return flips the lever — the engine only enforces what the policy returns.
			policy.EvaluateFn = ctx => new RelevanceTier(ctx.PlayerId == idA ? TestTierRules.Normal : TestTierRules.Gated);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical)
				&& !Fixture.Interest.IsInterested(Fixture.GetPlayer(Fixture.ClientB), canonical), 5.0), Is.True);

			TestContext.WriteLine(
				"Policy seam: flipping the consumer policy's returned tier flipped the enforced interest " +
				"lever in the opposite direction — the engine enforces, it does not decide.");
		}

		[Test]
		public void NonSpatialPolicy_DrivesLevers_NoSpatialAssumptions()
		{
			var policy = new ImportanceTagPolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);

			// A non-spatial signal (an importance tag the game maintains) drives relevance:
			// low importance (tag 0) gates the entity, high importance (tag 1) reveals it.
			policy.Importance[canonical] = 0;
			Assert.That(Fixture.PumpUntil(() => !Fixture.Interest.IsInterested(playerA, canonical)
				&& policy.CallCount > 0, 5.0), Is.True,
				"A low-importance entity must be gated by the non-spatial policy.");

			policy.Importance[canonical] = 1;
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True,
				"Raising the importance tag must reveal the entity — relevance came from the tag, not space.");

			TestContext.WriteLine(
				"Consumer-agnosticism: an importance-tag policy (no position, distance, or occlusion " +
				"anywhere in the engine or the context) drove the interest lever in both directions.");
		}
	}
}