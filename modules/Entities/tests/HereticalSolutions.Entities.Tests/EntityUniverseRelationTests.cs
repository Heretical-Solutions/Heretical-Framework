using System;
using System.Collections.Generic;
using System.Linq;

using NUnit.Framework;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.ArchECS;
using HereticalSolutions.Entities.Multiworld;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Universe relations and wildcards: add/query/remove through canonical
	/// identity, add-time endpoint validation (live canonical entities only),
	/// generation-safe endpoints (a recycled slot never aliases a relation
	/// endpoint; stale resolution fails honestly), the target-despawn policy
	/// (keep-stale-and-reject composes — edges survive as declared graph state
	/// while live resolution fails; cleanup is an explicit seam), cross-domain
	/// traversal with per-domain resolver-mediated endpoint access, the
	/// wildcard-iteration shape (canonical edges in both directions, no fake
	/// global join), the cleanup cascade in both directions, membership
	/// lifecycle composition, snapshot capture/restore of relation state, and
	/// the adversarial boundaries (foreign-universe and invalid references,
	/// natively destroyed endpoints, duplicate-key rules, empty keys,
	/// disposal).
	/// </summary>
	public class EntityUniverseRelationTests
	{
		private const int SimulationDomain = 1;

		private const int PresentationDomain = 2;

		private const int ProofUniverseId = 1;

		private static EntityUniverse CreateUniverse(
			ArchECSEntityManager simulation,
			ArchECSEntityManager presentation)
		{
			var universe = new EntityUniverse(ProofUniverseId);
			universe.TryRegisterDomain(SimulationDomain, simulation);
			universe.TryRegisterDomain(PresentationDomain, presentation);
			return universe;
		}

		private static UniverseEntityRef SpawnIn(
			EntityUniverse universe,
			int domainId)
		{
			Assert.IsTrue(universe.TrySpawnCanonical(new SpawnRequest(), domainId, out var entity, out _));
			return entity;
		}

		private static void DestroyNatively(
			EntityUniverse universe,
			ArchECSEntityManager manager,
			UniverseEntityRef entity,
			int domainId)
		{
			Assert.IsTrue(universe.TryResolveLive(entity, domainId, out var descriptor));
			manager.World.Destroy(((ArchECSEntityDescriptor)descriptor).Entity);
		}

		// ------------------------------------------------------------------
		// Add / query / remove through canonical identity resolution.
		// ------------------------------------------------------------------

		[Test]
		public void RelationAdd_Query_Remove_ThroughCanonicalIdentity()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(target, stored, "The query reports the stored canonical target");

			var outgoing = universe.RelationsOf(source).ToList();
			Assert.AreEqual(1, outgoing.Count);
			Assert.AreEqual(new UniverseRelationEdge(source, "targets", target), outgoing[0]);

			var incoming = universe.RelationsTo(target).ToList();
			Assert.AreEqual(1, incoming.Count, "The graph mirrors the edge onto the target");
			Assert.AreEqual(source, incoming[0].Source);

			Assert.IsTrue(universe.TryRemoveRelation(source, "targets"));
			Assert.IsFalse(universe.TryGetRelation(source, "targets", out _));
			Assert.IsFalse(universe.TryRemoveRelation(source, "targets"),
				"Removing a missing edge is an honest false");
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
			Assert.AreEqual(0, universe.RelationsTo(target).Count(),
				"The mirrored received relation is abandoned on removal");
		}

		[Test]
		public void RelationDuplicateKey_DoesNotReplaceStoredTarget()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var first = SpawnIn(universe, SimulationDomain);
			var second = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", first));
			Assert.IsFalse(universe.TryAddRelation(source, "targets", second),
				"A duplicate key does not replace the stored target");

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(first, stored, "The first stored target is unchanged");
			Assert.AreEqual(1, universe.RelationsOf(source).Count());
			Assert.AreEqual(0, universe.RelationsTo(second).Count(),
				"The rejected add writes no mirror");
		}

		[Test]
		public void RelationMultipleKeysAndSelfRelation_EnumerateAndResolve()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var self = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			var liked = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(self, "targets", target));
			Assert.IsTrue(universe.TryAddRelation(self, "likes", liked));
			Assert.IsTrue(universe.TryAddRelation(self, "self-reference", self),
				"A self-relation is permitted");

			var edges = universe.RelationsOf(self).ToList();
			Assert.AreEqual(3, edges.Count);

			foreach (var edge in edges)
			{
				Assert.IsTrue(universe.TryResolveRelation(self, edge.Key, SimulationDomain, out _),
					$"The edge under key '{edge.Key}' resolves");
			}

			var incoming = universe.RelationsTo(self).ToList();
			Assert.AreEqual(1, incoming.Count, "The self-relation mirrors onto the same node");
			Assert.AreEqual(self, incoming[0].Source);
			Assert.AreEqual(self, incoming[0].Target);
		}

		[Test]
		public void RelationEmptyOrNullKey_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsFalse(universe.TryAddRelation(source, null, target));
			Assert.IsFalse(universe.TryAddRelation(source, string.Empty, target));
			Assert.IsFalse(universe.TryRemoveRelation(source, null));
			Assert.IsFalse(universe.TryGetRelation(source, string.Empty, out _));
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
		}

		// ------------------------------------------------------------------
		// Add-time endpoint validation honesty.
		// ------------------------------------------------------------------

		[Test]
		public void RelationForeignUniverseEndpoints_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			var foreignSource = new UniverseEntityRef(0, 0, ProofUniverseId + 1);
			var foreignTarget = new UniverseEntityRef(0, 0, ProofUniverseId + 1);

			Assert.IsFalse(universe.TryAddRelation(foreignSource, "targets", target),
				"A foreign-universe source is rejected");
			Assert.IsFalse(universe.TryAddRelation(source, "targets", foreignTarget),
				"A foreign-universe target is rejected");
			Assert.AreEqual(0, universe.RelationsOf(source).Count(),
				"A rejected add writes nothing");
		}

		[Test]
		public void RelationInvalidEndpoints_Rejected()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsFalse(universe.TryAddRelation(UniverseEntityRef.None, "targets", target));
			Assert.IsFalse(universe.TryAddRelation(source, "targets", UniverseEntityRef.None));
			Assert.IsFalse(universe.TryAddRelation(
				new UniverseEntityRef(-1, 0, ProofUniverseId), "targets", target));
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
		}

		[Test]
		public void RelationRetiredEndpoint_RejectedAtAdd()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryDespawnCanonical(target));
			Assert.IsFalse(universe.IsCanonicalAlive(target));

			Assert.IsFalse(universe.TryAddRelation(source, "targets", target),
				"A retired endpoint is rejected at add time");
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
		}

		[Test]
		public void RelationNativelyDestroyedEndpoint_RejectedAtAdd()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			DestroyNatively(universe, simulation, target, SimulationDomain);

			Assert.IsFalse(universe.IsCanonicalAlive(target));
			Assert.IsTrue(universe.IsCanonicalRegistered(target),
				"The canonical record survives native destruction");

			Assert.IsFalse(universe.TryAddRelation(source, "targets", target),
				"A natively destroyed endpoint is rejected at add time");
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
		}

		// ------------------------------------------------------------------
		// Generation-safe endpoints.
		// ------------------------------------------------------------------

		[Test]
		public void RelationRecycledSlot_DoesNotAliasRelationEndpoint()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var first = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(first, "targets", target));
			Assert.IsTrue(universe.TryDespawnCanonical(first));

			var recycled = SpawnIn(universe, SimulationDomain);
			Assert.AreEqual(first.Id, recycled.Id, "The slot is recycled");
			Assert.AreEqual(first.Generation + 1, recycled.Generation,
				"The generation distinguishes the lifetimes");

			Assert.IsFalse(universe.TryGetRelation(recycled, "targets", out _),
				"The recycled occupant starts without the stale endpoint's relations");
			Assert.AreEqual(0, universe.RelationsOf(recycled).Count());

			Assert.IsTrue(universe.TryGetRelation(first, "targets", out var staleStored),
				"The stale edge survives as declared graph state");
			Assert.AreEqual(target, staleStored);

			Assert.IsTrue(universe.TryAddRelation(recycled, "targets", target),
				"The recycled occupant builds its own relations");
			Assert.AreEqual(1, universe.RelationsOf(recycled).Count());
			Assert.AreEqual(1, universe.RelationsOf(first).Count(),
				"The stale source keeps its own edge under its own reference");
		}

		[Test]
		public void RelationStaleSourceResolution_FailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryDespawnCanonical(source));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out _),
				"The graph query reports the declared state");

			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", SimulationDomain, out var descriptor),
				"A stale source cannot resolve through the relation");
			Assert.IsNull(descriptor);
		}

		// ------------------------------------------------------------------
		// Target-despawn policy: keep-stale-and-reject composes.
		// ------------------------------------------------------------------

		[Test]
		public void RelationTargetDespawned_EdgeSurvives_ResolutionFailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryDespawnCanonical(target));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored),
				"The edge survives the target despawn");
			Assert.AreEqual(target, stored);
			Assert.AreEqual(1, universe.RelationsOf(source).Count());

			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", SimulationDomain, out var descriptor),
				"Resolution of the retired target fails honestly");
			Assert.IsNull(descriptor);

			Assert.IsTrue(universe.TryCleanupRelations(source),
				"Explicit cleanup removes the stale edge");
			Assert.IsFalse(universe.TryGetRelation(source, "targets", out _));
		}

		[Test]
		public void RelationTargetNativelyDestroyed_ResolutionFailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			DestroyNatively(universe, simulation, target, SimulationDomain);

			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", SimulationDomain, out _),
				"A natively destroyed target fails relation resolution honestly");
			Assert.IsTrue(universe.TryGetRelation(source, "targets", out _),
				"The graph still reports the declared edge");
		}

		[Test]
		public void RelationDespawnDoesNotTouchGraph_ExplicitCleanupComposes()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var despawned = SpawnIn(universe, SimulationDomain);
			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(despawned, "targets", target));
			Assert.IsTrue(universe.TryAddRelation(source, "targets", despawned));
			Assert.IsTrue(universe.TryDespawnCanonical(despawned));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(despawned, stored,
				"The edge toward the despawned entity survives as declared graph state");
			Assert.IsTrue(universe.TryGetRelation(despawned, "targets", out _),
				"The despawned entity's own node survives");

			Assert.IsFalse(universe.TryResolveRelation(source, "targets", SimulationDomain, out _),
				"The edge to the retired target fails resolution");
			Assert.IsFalse(universe.TryResolveRelation(despawned, "targets", SimulationDomain, out _),
				"The stale source cannot resolve");

			Assert.IsTrue(universe.TryCleanupRelations(source),
				"Explicit cleanup is the application-driven teardown");
			Assert.IsFalse(universe.TryGetRelation(source, "targets", out _));
			Assert.AreEqual(0, universe.RelationsTo(despawned).Count(),
				"The mirror on the despawned node is abandoned by the cleanup cascade");
		}

		// ------------------------------------------------------------------
		// Cross-domain traversal: per-domain resolution, no fake join.
		// ------------------------------------------------------------------

		[Test]
		public void RelationCrossDomain_EndpointsResolvePerDomain()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			Assert.IsTrue(universe.TryAttachDomain(target, PresentationDomain));

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", SimulationDomain, out var simulationDescriptor));
			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out var presentationDescriptor));

			Assert.AreNotEqual(simulationDescriptor.Ref, presentationDescriptor.Ref,
				"Each domain resolves its own membership of the canonical target");
		}

		[Test]
		public void RelationTargetWithoutMembershipInDomain_ResolutionFailsHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", SimulationDomain, out _));

			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", PresentationDomain, out var descriptor),
				"A target without a membership in the domain does not resolve");
			Assert.IsNull(descriptor, "There is no fake global join across domains");
		}

		[Test]
		public void RelationUnknownDomain_Throws()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			Assert.Throws<InvalidOperationException>(
				() => universe.TryResolveRelation(source, "targets", 99, out _),
				"An unknown domain is a programmer error, like the other domain-addressed calls");
		}

		// ------------------------------------------------------------------
		// Wildcard iteration shape.
		// ------------------------------------------------------------------

		[Test]
		public void RelationWildcardIteration_YieldsCanonicalEdges_ResolvedPerDomain()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var simulationTarget = SpawnIn(universe, SimulationDomain);
			var presentationTarget = SpawnIn(universe, PresentationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", simulationTarget));
			Assert.IsTrue(universe.TryAddRelation(source, "likes", presentationTarget));

			var edges = universe.RelationsOf(source).ToList();
			Assert.AreEqual(2, edges.Count, "The traversal yields every outgoing canonical edge");

			var byKey = edges.ToDictionary(edge => edge.Key, StringComparer.Ordinal);
			Assert.AreEqual(simulationTarget, byKey["targets"].Target);
			Assert.AreEqual(presentationTarget, byKey["likes"].Target);

			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", SimulationDomain, out var resolvedSimulation));
			Assert.IsTrue(universe.TryResolveRelation(
				source, "likes", PresentationDomain, out var resolvedPresentation),
				"Endpoint access is resolver-mediated per domain");

			Assert.AreEqual(1, universe.RelationsTo(simulationTarget).Count());
			Assert.AreEqual(source, universe.RelationsTo(simulationTarget).Single().Source);
			Assert.AreEqual(1, universe.RelationsTo(presentationTarget).Count());
			Assert.AreEqual(source, universe.RelationsTo(presentationTarget).Single().Source);
		}

		[Test]
		public void RelationUnknownStaleOrCleanedEndpoints_WildcardYieldsEmpty()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			Assert.AreEqual(0, universe.RelationsOf(new UniverseEntityRef(0, 0, ProofUniverseId + 1)).Count());
			Assert.AreEqual(0, universe.RelationsOf(UniverseEntityRef.None).Count());
			Assert.AreEqual(0, universe.RelationsTo(UniverseEntityRef.None).Count());
			Assert.AreEqual(0, universe.RelationsTo(new UniverseEntityRef(0, 0, ProofUniverseId + 1)).Count());

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryCleanupRelations(source));

			Assert.AreEqual(0, universe.RelationsOf(source).Count(),
				"A cleaned endpoint holds no relation state");
			Assert.AreEqual(0, universe.RelationsTo(target).Count());
		}

		// ------------------------------------------------------------------
		// Cleanup cascade.
		// ------------------------------------------------------------------

		[Test]
		public void RelationCleanup_RemovesEdgesInBothDirections()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var first = SpawnIn(universe, SimulationDomain);
			var second = SpawnIn(universe, SimulationDomain);
			var shared = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(first, "targets", shared));
			Assert.IsTrue(universe.TryAddRelation(second, "targets", shared));

			Assert.IsTrue(universe.TryCleanupRelations(shared));

			Assert.IsFalse(universe.TryGetRelation(first, "targets", out _));
			Assert.IsFalse(universe.TryGetRelation(second, "targets", out _));
			Assert.AreEqual(0, universe.RelationsOf(first).Count());
			Assert.AreEqual(0, universe.RelationsOf(second).Count());
			Assert.AreEqual(0, universe.RelationsTo(shared).Count());

			Assert.IsFalse(universe.TryCleanupRelations(shared),
				"The cleaned node is dropped; a second cleanup is an honest false");
		}

		[Test]
		public void RelationCleanupOfNonParticipant_False()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var stranger = SpawnIn(universe, SimulationDomain);

			Assert.IsFalse(universe.TryCleanupRelations(stranger),
				"A never-related entity holds no relation state");
			Assert.IsFalse(universe.TryCleanupRelations(new UniverseEntityRef(0, 0, ProofUniverseId + 1)),
				"A foreign reference holds no relation state here");
			Assert.IsFalse(universe.TryCleanupRelations(UniverseEntityRef.None));
		}

		[Test]
		public void RelationReAddAfterCleanup_StartsFreshNode()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryCleanupRelations(source));

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			var edges = universe.RelationsOf(source).ToList();
			Assert.AreEqual(1, edges.Count);
			Assert.AreEqual(source, edges[0].Source,
				"The fresh node carries the canonical source identity, not a default");
			Assert.IsTrue(universe.TryResolveRelation(source, "targets", SimulationDomain, out _));
		}

		// ------------------------------------------------------------------
		// Membership lifecycle composition.
		// ------------------------------------------------------------------

		[Test]
		public void RelationAttachDetachAfterAdd_ResolutionFollowsMemberships()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsFalse(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out _));

			Assert.IsTrue(universe.TryAttachDomain(target, PresentationDomain));
			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out _));

			Assert.IsTrue(universe.TryDetachDomain(target, PresentationDomain));
			Assert.IsFalse(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out _));
			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", SimulationDomain, out _),
				"The primary-domain resolution is unaffected by the secondary detach");
		}

		// ------------------------------------------------------------------
		// Snapshot capture/restore of relation state.
		// ------------------------------------------------------------------

		[Test]
		public void RelationCapture_RestoresRelationsAndQueries()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			Assert.IsTrue(universe.TryAttachDomain(target, PresentationDomain));
			var elsewhere = SpawnIn(universe, PresentationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryAddRelation(source, "likes", elsewhere));
			Assert.IsTrue(universe.TryAddRelation(target, "mirrored-from", source));

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var captured);
			Assert.AreEqual(3, captured.Relations.Length,
				"Capture records every directed edge");

			Assert.IsTrue(universe.TryAddRelation(source, "extra", elsewhere));

			Assert.IsTrue(store.Restore(1));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out _));
			Assert.IsTrue(universe.TryGetRelation(source, "likes", out _));
			Assert.IsTrue(universe.TryGetRelation(target, "mirrored-from", out _));
			Assert.IsFalse(universe.TryGetRelation(source, "extra", out _),
				"The post-capture relation is rolled back");

			Assert.IsTrue(universe.TryResolveRelation(
				source, "targets", PresentationDomain, out _),
				"The cross-domain relation resolves through the restored memberships");
			Assert.AreEqual(1, universe.RelationsOf(target).Count());
			Assert.AreEqual(1, universe.RelationsTo(source).Count(),
				"The mirrored received index is reconstructed from the captured edges");
		}

		[Test]
		public void RelationCaptureIncludesStaleEdges_RestoredVerbatim()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));
			Assert.IsTrue(universe.TryDespawnCanonical(target));

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var captured);
			Assert.AreEqual(1, captured.Relations.Length,
				"The keep-stale edge is captured declared state");

			Assert.IsTrue(store.Restore(1));

			Assert.IsTrue(universe.TryGetRelation(source, "targets", out var stored));
			Assert.AreEqual(target, stored, "The stale edge restores verbatim");
			Assert.IsFalse(
				universe.TryResolveRelation(source, "targets", SimulationDomain, out _),
				"Resolution fails honestly against the restored state");
		}

		[Test]
		public void RelationStateEquals_DetectsRelationDifferences()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);

			var store = new UniverseSnapshotStore(universe);
			store.Capture(1);
			store.TryGet(1, out var before);

			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			store.Capture(2);
			store.TryGet(2, out var after);
			Assert.IsFalse(before.StateEquals(after),
				"A relation-only difference breaks structural equality");

			store.Capture(3);
			store.TryGet(3, out var again);
			Assert.IsTrue(after.StateEquals(again),
				"Same-state captures of the relation state are structurally equal");
		}

		// ------------------------------------------------------------------
		// Disposal.
		// ------------------------------------------------------------------

		[Test]
		public void RelationOperations_AfterDispose_FailHonestly()
		{
			using var simulation = new ArchECSEntityManager(worldId: 0);
			using var presentation = new ArchECSEntityManager(worldId: 1);
			using var universe = CreateUniverse(simulation, presentation);

			var source = SpawnIn(universe, SimulationDomain);
			var target = SpawnIn(universe, SimulationDomain);
			Assert.IsTrue(universe.TryAddRelation(source, "targets", target));

			universe.Dispose();

			Assert.IsFalse(universe.TryAddRelation(source, "targets", target));
			Assert.IsFalse(universe.TryRemoveRelation(source, "targets"));
			Assert.IsFalse(universe.TryGetRelation(source, "targets", out _));
			Assert.IsFalse(universe.TryResolveRelation(
				source, "targets", SimulationDomain, out _));
			Assert.IsFalse(universe.TryCleanupRelations(source));
			Assert.AreEqual(0, universe.RelationsOf(source).Count());
			Assert.AreEqual(0, universe.RelationsTo(target).Count());
		}
	}
}