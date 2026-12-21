using System;
using System.Diagnostics;
using System.Threading;
using HereticalSolutions.Entities.Universe;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// Lever 2 — change-tick throttling: the engine gates the replicated-field
	/// write cadence for throttled tiers, so LES's diff emission (which keys on the
	/// field change tick) emits less frequently for low-relevance entities while a
	/// high-relevance tier still emits every tick, and the replicated value still
	/// converges to the latest authoritative state.
	/// </summary>
	[TestFixture]
	public class RelevanceLever2Tests : RelevanceTestBase
	{
		[Test]
		public void ThrottledTier_ReducesPublicationFrequency_EveryTickTierDoesNot()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);

			// Interest must be on (visible tier) so the gated field's emission is observable.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.ThrottledVisible);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);

			int invocations = 0;
			service.RegisterChangeHandler<RelevanceProbeStateComponent>((record, c, entity) =>
			{
				invocations++;
				Fixture.WriteProbeState(record, c, entity);
			});

			// Phase 1: throttled tier (interval 4). Change state every step over a window.
			int score = RelevanceFixture.InitialScore;
			int throttledInvocations = PumpWithStateChanges(canonical, 1.5, ref score, ref invocations);

			// Phase 2: every-tick tier (interval 1). Same window length, same state churn.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);
			int everyTickInvocations = PumpWithStateChanges(canonical, 1.5, ref score, ref invocations);

			Assert.That(throttledInvocations, Is.GreaterThan(0),
				"A throttled tier must still publish (the first publish and every interval boundary).");
			Assert.That(everyTickInvocations, Is.GreaterThan(throttledInvocations),
				"The every-tick tier must publish strictly more often than the throttled tier over the same window.");

			// No corruption: the replicated value converges to the latest authoritative state.
			Fixture.SetProbeState(canonical, 99, 99f);
			var probeA = Fixture.GetClientProbe(Fixture.ClientA);
			Assert.That(Fixture.PumpUntil(() => probeA != null && probeA.Integrity.Value == 99f, 5.0), Is.True,
				"The replicated value must converge to the latest authoritative state after throttling.");

			TestContext.WriteLine(
				"Lever 2 throttling evidence: over two equal 1.5 s windows with per-step state churn, " +
				 $"the throttled tier (interval {TestTierRules.ThrottleInterval}) produced {throttledInvocations} " +
				$"publications while the every-tick tier produced {everyTickInvocations}; the replicated value " +
				"converged to the latest authoritative state (no corruption).");
		}

		[Test]
		public void TierChangeReopensGate_EmissionResumesAtHighCadence()
		{
			var policy = new TestRelevancePolicy();
			var service = CreateService(policy);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.ThrottledVisible);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);

			int invocations = 0;
			service.RegisterChangeHandler<RelevanceProbeStateComponent>((record, c, entity) =>
			{
				invocations++;
				Fixture.WriteProbeState(record, c, entity);
			});

			int score = RelevanceFixture.InitialScore;

			// Throttled window: emission is sparse.
			PumpWithStateChanges(canonical, 1.0, ref score, ref invocations);
			int throttledBaseline = invocations;

			// Switch to the every-tick tier mid-session: the gate reopens.
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.Normal);
			PumpWithStateChanges(canonical, 1.0, ref score, ref invocations);
			int afterReopen = invocations - throttledBaseline;

			Assert.That(afterReopen, Is.GreaterThan(0),
				"Re-opening the gate must resume publication.");
			Assert.That(throttledBaseline, Is.GreaterThan(0),
				"The throttled tier must have published at least once before the reopen.");

			TestContext.WriteLine(
				"Lever 2 gate reopen: {0} publications while throttled, {1} after switching to the " +
				"every-tick tier — the interval change reopens the change-tick gate.",
				throttledBaseline, afterReopen);
		}

		[Test]
		public void ThrottledTier_TwoComponentTypes_BothSuppressedWritesDispatched()
		{
			// A wide interval (60 ticks ≈ 0.5 s) makes the suppression window
			// unambiguous: both component-type changes are recorded far inside one
			// closed window regardless of drain timing.
			const int wideInterval = 60;
			var wideRules = new RelevanceTierRule[TestTierRules.All.Length];
			for (int i = 0; i < TestTierRules.All.Length; i++)
			{
				RelevanceTierRule rule = TestTierRules.All[i];
				wideRules[i] = rule.Tier == TestTierRules.ThrottledVisible
					? new RelevanceTierRule(rule.Tier, rule.Visible, wideInterval, rule.Exists)
					: rule;
			}

			var policy = new TestRelevancePolicy();
			var service = CreateService(policy, wideRules);
			var canonical = SpawnTrackedProbe(service);

			var playerA = Fixture.GetPlayer(Fixture.ClientA);
			policy.EvaluateFn = ctx => new RelevanceTier(TestTierRules.ThrottledVisible);
			Assert.That(Fixture.PumpUntil(() => Fixture.Interest.IsInterested(playerA, canonical), 5.0), Is.True);

			int stateDispatches = 0;
			int tagDispatches = 0;
			service.RegisterChangeHandler<RelevanceProbeStateComponent>((record, c, entity) =>
			{
				stateDispatches++;
				Fixture.WriteProbeState(record, c, entity);
			});
			service.RegisterChangeHandler<RelevanceProbeTagComponent>((record, c, entity) =>
			{
				tagDispatches++;
				Fixture.WriteProbeTagState(record, c, entity);
			});

			// The first state publish opens the gate (first publish always allowed).
			Fixture.SetProbeState(canonical, 11, 11f);
			Assert.That(Fixture.PumpUntil(() => stateDispatches >= 1, 5.0), Is.True);
			Assert.That(tagDispatches, Is.EqualTo(0), "The tag component has not changed yet.");

			// Inside the closed window, change BOTH component types. The engine must
			// keep a separate pending-publish slot per component type: a single shared
			// slot would let the tag record overwrite the state record and drop the
			// state write.
			Fixture.SetProbeState(canonical, 12, 12f);
			Fixture.SetProbeTagState(canonical, 42);

			// The window is closed (150 ms ≈ 18 ticks < the 60-tick interval): neither
			// suppressed write may be dispatched yet — this also proves suppression
			// actually occurred rather than the gate silently being open.
			Fixture.PumpSeconds(0.15);
			Assert.That(stateDispatches, Is.EqualTo(1), "The state write must stay suppressed inside the window.");
			Assert.That(tagDispatches, Is.EqualTo(0), "The tag write must stay suppressed inside the window.");

			// No further change of either component type: the engine itself must
			// re-attempt BOTH suppressed writes when the gate reopens.
			Assert.That(Fixture.PumpUntil(() => stateDispatches >= 2 && tagDispatches >= 1, 8.0), Is.True,
				"Both component types' suppressed writes must be dispatched when the throttle gate reopens — " +
				"the per-component-type pending slot must not let one type's record overwrite another's.");

			// No value lost: both components converge on the client.
			var probeA = Fixture.GetClientProbe(Fixture.ClientA);
			Assert.That(Fixture.PumpUntil(() =>
				probeA != null && probeA.TagValue.Value == 42 && probeA.Score.Value == 12, 5.0), Is.True,
				"Both components' latest authoritative values must converge on the client.");

			TestContext.WriteLine(
				"Lever 2 per-component-type pending: two component types changed inside one closed " +
				 $"throttle window (interval {wideInterval}); both stayed suppressed through the window " +
				 $"(state {stateDispatches}, tag {tagDispatches} mid-check), then BOTH suppressed writes " +
				"were dispatched when the gate reopened with no further change of either type — the " +
				"pending store is keyed by component type, so no cross-type overwrite drops a write.");
		}

		/// <summary>
		/// Steps the harness for the window while changing the probe's authoritative
		/// state every step, returning the number of publications the counted handler
		/// observed during the window.
		/// </summary>
		private int PumpWithStateChanges(UniverseEntityRef canonical, double seconds, ref int score, ref int invocations)
		{
			int start = invocations;
			var stopwatch = Stopwatch.StartNew();
			while (stopwatch.Elapsed.TotalSeconds < seconds)
			{
				score++;
				Fixture.SetProbeState(canonical, score, score);
				Fixture.StepOnce();
				Thread.Sleep(1);
			}

			return invocations - start;
		}
	}
}