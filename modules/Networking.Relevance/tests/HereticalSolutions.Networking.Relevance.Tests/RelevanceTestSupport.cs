using System;
using HereticalSolutions.Entities.Universe;
using HereticalSolutions.Networking.LiteEntitySystem;
using LiteEntitySystem;
using NUnit.Framework;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// The tier values and lever mappings the relevance proofs configure. The
	/// well-known tier values are conveniences; the rules are consumer-configured,
	/// so a custom tier value (ThrottledVisible, Gated) demonstrates that a game
	/// can extend the tier scheme with its own semantics.
	/// </summary>
	public static class TestTierRules
	{
		/// <summary>Gated and non-existent: the entity must not replicate.</summary>
		public const int Hidden = 0;

		/// <summary>Gated and throttled.</summary>
		public const int Low = 1;

		/// <summary>Visible, every tick, exists: the ordinary control tier.</summary>
		public const int Normal = 2;

		/// <summary>Visible, every tick, exists.</summary>
		public const int High = 3;

		/// <summary>Visible and throttled: the update-interval lever with delivery evidence.</summary>
		public const int ThrottledVisible = 10;

		/// <summary>Gated but existing: isolates the field-visibility lever.</summary>
		public const int Gated = 11;

		/// <summary>The update interval the throttled tiers enforce.</summary>
		public const int ThrottleInterval = 4;

		/// <summary>The full tier-to-lever mapping the proofs use.</summary>
		public static readonly RelevanceTierRule[] All =
		{
			new RelevanceTierRule(Hidden, visible: false, updateIntervalTicks: 1, exists: false),
			new RelevanceTierRule(Low, visible: false, updateIntervalTicks: ThrottleInterval, exists: true),
			new RelevanceTierRule(Normal, visible: true, updateIntervalTicks: 1, exists: true),
			new RelevanceTierRule(High, visible: true, updateIntervalTicks: 1, exists: true),
			new RelevanceTierRule(ThrottledVisible, visible: true, updateIntervalTicks: ThrottleInterval, exists: true),
			new RelevanceTierRule(Gated, visible: false, updateIntervalTicks: 1, exists: true),
		};
	}

	/// <summary>
	/// The configurable consumer policy the proofs inject: a delegate decides the
	/// tier per evaluation context, and the call count proves the engine calls the
	/// policy per tracked (player, entity) pair per evaluation.
	/// </summary>
	public sealed class TestRelevancePolicy : IRelevancePolicy
	{
		/// <summary>The delegate deciding the tier; null yields the ordinary tier.</summary>
		public Func<RelevanceContext, RelevanceTier> EvaluateFn;

		/// <summary>The number of evaluations the engine has run through this policy.</summary>
		public int CallCount;

		/// <inheritdoc/>
		public RelevanceTier Evaluate(RelevanceContext context)
		{
			CallCount++;
			return EvaluateFn?.Invoke(context) ?? new RelevanceTier(TestTierRules.Normal);
		}
	}

	/// <summary>
	/// A consumer-agnostic policy that drives relevance from a non-spatial
	/// importance tag rather than any position: the tag dictionary is the game's
	/// own state, proving the engine carries no spatial assumptions.
	/// </summary>
	public sealed class ImportanceTagPolicy : IRelevancePolicy
	{
		/// <summary>The per-entity importance tag the game supplies.</summary>
		public readonly System.Collections.Generic.Dictionary<UniverseEntityRef, int> Importance =
			new System.Collections.Generic.Dictionary<UniverseEntityRef, int>();

		/// <summary>The tier a high-importance entity receives.</summary>
		public int HighImportanceTier = TestTierRules.Normal;

		/// <summary>The tier a low-importance entity receives.</summary>
		public int LowImportanceTier = TestTierRules.Gated;

		/// <summary>The number of evaluations the engine has run through this policy.</summary>
		public int CallCount;

		/// <inheritdoc/>
		public RelevanceTier Evaluate(RelevanceContext context)
		{
			CallCount++;
			int importance;
			Importance.TryGetValue(context.Canonical, out importance);
			return new RelevanceTier(importance > 0 ? HighImportanceTier : LowImportanceTier);
		}
	}

	/// <summary>
	/// The shared relevance proof harness: owns the fixture and the service
	/// composition (the engine wired to the server tick driver's pre-universe
	/// phase, so enforcement runs on the declared tick cadence).
	/// </summary>
	public abstract class RelevanceTestBase
	{
		/// <summary>The proof harness.</summary>
		protected RelevanceFixture Fixture;

		/// <summary>Builds the fixture.</summary>
		[SetUp]
		public void CreateFixture()
		{
			Fixture = new RelevanceFixture();
		}

		/// <summary>Disposes the fixture.</summary>
		[TearDown]
		public void DisposeFixture()
		{
			Fixture?.Dispose();
			Fixture = null;
		}

		/// <summary>
		/// Creates the relevance engine over the fixture's seams and wires it to
		/// the server tick driver's pre-universe phase.
		/// </summary>
		/// <param name="policy">The consumer policy.</param>
		/// <param name="rules">The tier rules; the shared set when null.</param>
		/// <returns>The composed engine.</returns>
		protected RelevanceService CreateService(IRelevancePolicy policy, RelevanceTierRule[] rules = null)
		{
			var service = new RelevanceService(
				Fixture.Server.EntityManager,
				Fixture.ServerReplication,
				Fixture.Interest,
				policy,
				rules ?? TestTierRules.All);

			Fixture.ServerDriver.PhaseExecuted += (phase, tick) =>
			{
				if (phase == LesTickPhase.BeforeUniversePhase)
				{
					service.Evaluate();
				}
			};

			return service;
		}

		/// <summary>
		/// Spawns the probe, declares its interest group, tracks it (with an optional
		/// recreate factory), and tracks both players.
		/// </summary>
		/// <param name="service">The engine.</param>
		/// <param name="recreate">The optional lifecycle recreate factory.</param>
		/// <returns>The probe canonical reference.</returns>
		protected UniverseEntityRef SpawnTrackedProbe(RelevanceService service, Func<UniverseEntityRef, EntityLogic> recreate = null)
		{
			var canonical = Fixture.SpawnProbe();
			Fixture.Interest.SetInterestGroup(canonical, SyncGroup.SyncGroup1);
			service.TryTrack(canonical, recreate);
			service.RegisterChangeHandler<RelevanceProbeStateComponent>(Fixture.WriteProbeState);
			service.TryTrackPlayer(Fixture.GetPlayer(Fixture.ClientA));
			service.TryTrackPlayer(Fixture.GetPlayer(Fixture.ClientB));
			return canonical;
		}
	}
}