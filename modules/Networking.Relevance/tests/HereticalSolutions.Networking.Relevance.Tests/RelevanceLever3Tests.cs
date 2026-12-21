using System;
using System.Collections.Generic;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// Lever 3 — dynamic lifecycle: the engine removes the network entity when the
	/// aggregate relevance crosses below the existence threshold and re-creates it
	/// through the consumer's factory when it crosses back above. The creation-event
	/// leak (LES lifecycle events reach every client, not only interested ones) is
	/// asserted as the honest behaviour it is, not papered over.
	/// </summary>
	[TestFixture]
	public class RelevanceLever3Tests : RelevanceTestBase
	{
		[Test]
		public void ExistenceThresholdCrossing_DestroysAndRecreatesNetworkEntity()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service, c => Fixture.RecreateProbeNetwork(c));

			var serverProbe = Fixture.GetServerProbe(canonical);
			Assert.That(serverProbe, Is.Not.Null, "The probe must be bound before the lifecycle lever runs.");
			Assert.That(Fixture.PumpUntil(() => Fixture.GetClientProbe(Fixture.ClientA) != null
				&& Fixture.GetClientProbe(Fixture.ClientB) != null, 5.0), Is.True);

			// Cross below the existence threshold: every player's aggregate tier says "must not exist".
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Hidden);
			Assert.That(Fixture.PumpUntil(() => Fixture.GetServerProbe(canonical) == null, 5.0), Is.True,
				"The engine must remove the network entity when relevance crosses below the existence threshold.");
			Assert.That(serverProbe.IsDestroyed, Is.True, "The removed network object must be destroyed.");

			// Cross back above: the engine re-creates through the consumer factory.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);
			Assert.That(Fixture.PumpUntil(() => Fixture.GetServerProbe(canonical) != null, 5.0), Is.True,
				"The engine must re-create the network entity when relevance crosses back above the threshold.");
			var recreated = Fixture.GetServerProbe(canonical);
			Assert.That(recreated, Is.Not.SameAs(serverProbe), "Re-creation produces a fresh network object.");
			Assert.That(Fixture.PumpUntil(() => Fixture.GetClientProbe(Fixture.ClientA) != null
				&& !Fixture.GetClientProbe(Fixture.ClientA).IsDestroyed, 5.0), Is.True);

			TestContext.WriteLine(
				"Lever 3 lifecycle: crossing below the existence threshold destroyed the bound network " +
				"object; crossing back re-created it through the consumer factory (a fresh network object).");
		}

		[Test]
		public void CreationEventLeak_LifecycleReachesEveryClient_HonestBehaviour()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service, c => Fixture.RecreateProbeNetwork(c));

			Assert.That(Fixture.PumpUntil(() => Fixture.GetClientProbe(Fixture.ClientA) != null
				&& Fixture.GetClientProbe(Fixture.ClientB) != null, 5.0), Is.True);

			// Both players gated-and-non-existent: the entity is destroyed. The destroy is a
			// lifecycle event that LES broadcasts to EVERY client regardless of per-player interest
			// — the recorded creation-event leak. Per-player existence is not expressible over
			// LES 1.3.0, so the engine approximates it per entity via the aggregate relevance tier.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Hidden);
			Assert.That(Fixture.PumpUntil(() => Fixture.GetServerProbe(canonical) == null, 5.0), Is.True);

			// The destroy notification reaches both clients: their probe instances leave the live set.
			bool clientsSeeDestroy = Fixture.PumpUntil(
				() => Fixture.GetClientProbe(Fixture.ClientA) == null
					&& Fixture.GetClientProbe(Fixture.ClientB) == null,
				5.0);
			Assert.That(clientsSeeDestroy, Is.True,
				"The creation-event leak is honest: the all-client lifecycle event removed the probe from every client.");

			TestContext.WriteLine(
				"Creation-event leak (recorded limitation): the destroy removed the probe from both clients " +
				"even though neither player was interested — LES lifecycle events are all-client, so " +
				"per-player existence is not expressible over LES 1.3.0; the engine approximates it per " +
				"entity via the aggregate relevance tier.");
		}
	}
}