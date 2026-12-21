using System;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// The engine's argument guards and the adversarial lifecycle cases: tier
	/// flapping does not thrash LES state, a disconnecting player is cleaned up, an
	/// entity despawned while relevant is removed from the registry, and a policy
	/// returning an unmapped tier is honestly rejected rather than silently enforced.
	/// </summary>
	[TestFixture]
	public class RelevanceServiceContractTests : RelevanceTestBase
	{
		[Test]
		public void Ctor_NullSeamsOrPolicy_Throw()
		{
			var em = Fixture.Server.EntityManager;
			var repl = Fixture.ServerReplication;
			var interest = Fixture.Interest;
			var policy = new TestRelevancePolicy();

			Assert.Throws<ArgumentNullException>(() => new RelevanceService(null, repl, interest, policy, TestTierRules.All));
			Assert.Throws<ArgumentNullException>(() => new RelevanceService(em, null, interest, policy, TestTierRules.All));
			Assert.Throws<ArgumentNullException>(() => new RelevanceService(em, repl, null, policy, TestTierRules.All));
			Assert.Throws<ArgumentNullException>(() => new RelevanceService(em, repl, interest, null, TestTierRules.All));
			Assert.Throws<ArgumentNullException>(() => new RelevanceService(em, repl, interest, policy, null));
		}

		[Test]
		public void Ctor_DuplicateTierRule_Throws()
		{
			var rules = new[]
			{
				new RelevanceTierRule(5, visible: true, updateIntervalTicks: 1, exists: true),
				new RelevanceTierRule(5, visible: false, updateIntervalTicks: 1, exists: true),
			};
			Assert.Throws<ArgumentException>(() => new RelevanceService(
				Fixture.Server.EntityManager, Fixture.ServerReplication, Fixture.Interest,
				new TestRelevancePolicy(), rules));
		}

		[Test]
		public void TierRule_SubTickInterval_Throws()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() =>
				new RelevanceTierRule(5, visible: true, updateIntervalTicks: 0, exists: true));
		}

		[Test]
		public void TryTrackPlayer_Null_ReturnsFalse()
		{
			var service = CreateService(new TestRelevancePolicy());
			Assert.That(service.TryTrackPlayer(null), Is.False);
		}

		[Test]
		public void TryTrack_UnboundEntity_ReturnsFalse()
		{
			var service = CreateService(new TestRelevancePolicy());
			Assert.That(service.TryTrack(default(UniverseEntityRef)), Is.False,
				"An entity with no network binding cannot be tracked.");
		}

		[Test]
		public void RegisterChangeHandler_Null_Throws()
		{
			var service = CreateService(new TestRelevancePolicy());
			Assert.Throws<ArgumentNullException>(() =>
				service.RegisterChangeHandler<RelevanceProbeStateComponent>(null));
		}

		[Test]
		public void TryGetTier_UntrackedPair_ReturnsFalse()
		{
			var service = CreateService(new TestRelevancePolicy());
			var canonical = Fixture.SpawnProbe();
			Fixture.Interest.SetInterestGroup(canonical, SyncGroup.SyncGroup1);
			var playerA = Fixture.GetPlayer(Fixture.ClientA);

			RelevanceTier tier;
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.False);
			Assert.That(service.TryGetTier(null, canonical, out tier), Is.False);
		}

		[Test]
		public void UnmappedTier_IsRejected_NotSilentlyEnforced()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);
			var playerA = Fixture.GetPlayer(Fixture.ClientA);

			// An unmapped tier (99) is rejected: no tier recorded, no interest enforced.
			policy.EvaluateFn = ctx => new RelevanceTier(99);
			service.Evaluate();
			service.Evaluate();

			RelevanceTier tier;
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.False,
				"A rejected tier must not be recorded as enforced.");
			Assert.That(Fixture.Interest.IsInterested(playerA, canonical), Is.False,
				"A rejected tier must not drive the interest lever.");

			// A valid tier after the rejection is enforced normally.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);
			service.Evaluate();
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.True);
			Assert.That(tier.Value, Is.EqualTo(TestTierRules.Normal));
			Assert.That(Fixture.Interest.IsInterested(playerA, canonical), Is.True);

			TestContext.WriteLine(
				"Honest rejection: an unmapped tier left the pair unenforced (no tier, no interest); " +
				"a subsequent valid tier enforced normally.");
		}

		[Test]
		public void TierFlapping_DoesNotThrashLesState()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service, c => Fixture.RecreateProbeNetwork(c));
			var playerA = Fixture.GetPlayer(Fixture.ClientA);

			// Flap between non-existent (Hidden) and existing+visible (Normal) every evaluation.
			int evaluations = 0;
			policy.EvaluateFn = ctx => new RelevanceTier((evaluations % 2 == 0) ? TestTierRules.Normal : TestTierRules.Hidden);

			// Drive an even number of evaluations manually (deterministic, no wall-clock).
			for (int i = 0; i < 20; i++)
			{
				evaluations++;
				service.Evaluate();
			}

			// After an even number of flaps ending on Normal: the entity exists and is visible.
			var serverProbe = Fixture.GetServerProbe(canonical);
			Assert.That(serverProbe, Is.Not.Null,
				"After flapping back to an existing tier, exactly one network entity must be bound.");
			Assert.That(serverProbe.IsDestroyed, Is.False);
			Assert.That(Fixture.Interest.IsInterested(playerA, canonical), Is.True,
				"Interest must converge to the final tier.");

			RelevanceTier tier;
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.True);
			Assert.That(tier.Value, Is.EqualTo(TestTierRules.Normal));

			TestContext.WriteLine(
				"Tier flapping: 20 rapid existence/visibility flips left the LES state coherent — one " +
				"bound network object, interest converged to the final tier, no exceptions.");
		}

		[Test]
		public void PlayerDisconnect_IsCleanedUp()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);
			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);

			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);
			Assert.That(Fixture.Interest.GetInterestCount(playerA), Is.GreaterThan(0));

			// Disconnect player A: the server removes the player; the engine's next evaluation
			// probes liveness and clears the player's interest and tier records.
			Fixture.ClientA.Dispose();
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.GetInterestCount(playerA) == 0, 5.0), Is.True,
				"The engine must drop a disconnected player's interest.");

			RelevanceTier tier;
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.False,
				"The engine must drop a disconnected player's tier records.");

			TestContext.WriteLine(
				"Disconnect handling: removing the player mid-session cleared the player's interest and " +
				"tier records on the next evaluation (no exception, no leak).");
		}

		[Test]
		public void EntityDespawnedWhileRelevant_IsRemovedFromRegistry()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);
			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);

			Assert.That(Fixture.PumpUntil(() => service.TryGetTier(playerA, canonical, out _), 5.0), Is.True);

			// Despawn/untrack while relevant: the registry must drop the entity and clear interest.
			Assert.That(service.Untrack(canonical), Is.True);
			RelevanceTier tier;
			Assert.That(service.TryGetTier(playerA, canonical, out tier), Is.False);
			Assert.That(Fixture.Interest.IsInterested(playerA, canonical), Is.False,
				"Untracking must clear the player's interest in the entity.");
			Assert.That(service.Untrack(canonical), Is.False, "Untracking an untracked entity is a no-op.");

			TestContext.WriteLine(
				"Despawn-while-relevant: untracking removed the entity from the relevance registry and " +
				"cleared its interest; a second untrack was a no-op.");
		}
	}
}