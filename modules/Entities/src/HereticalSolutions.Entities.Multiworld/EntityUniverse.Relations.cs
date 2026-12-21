using System;
using System.Collections.Generic;

using HereticalSolutions.Entities.Universe;
using HereticalSolutions.Relations;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.Entities.Multiworld
{
	/// <summary>
	/// Relations and wildcards of the entity universe: first-class universe
	/// state composed over the merged relation-graph contracts, not
	/// component-embedded references.
	///
	/// Ownership: the relation surface lives at universe level (this
	/// package), composing the engine-agnostic <see
	/// cref="DirectedNamedGraphNode{TContents}"/> graph nodes — one node per
	/// participating canonical entity, keyed by the full canonical reference.
	/// The relation-graph module stays universe-free; the universe is the
	/// composition layer that gives the nodes canonical identity, endpoint
	/// validation, and per-domain resolution.
	///
	/// Identity: relation endpoints are canonical <see
	/// cref="UniverseEntityRef"/> values exclusively — never domain entity
	/// references or backend-native ids, which are independent identity
	/// spaces. Nodes are keyed by the full triple, so a recycled canonical
	/// slot (a new generation on the same slot id) is a different node and
	/// old edges never alias the new occupant. Adding a relation requires
	/// both endpoints to be live canonical entities of this universe; a
	/// foreign-universe, invalid, retired, or natively destroyed endpoint is
	/// rejected honestly at add time.
	///
	/// Target-despawn policy: the keep-stale-and-reject policy composes —
	/// universe despawn does not touch the relation graph. Edges whose
	/// endpoint was despawned or natively destroyed after the add survive as
	/// declared graph state: graph queries (<see cref="TryGetRelation"/>,
	/// <see cref="RelationsOf"/>, <see cref="RelationsTo"/>) report them, and
	/// live resolution (<see cref="TryResolveRelation"/>) fails honestly
	/// through the universe's generation-safe cross-domain resolver. An
	/// explicit cleanup seam (<see cref="TryCleanupRelations"/>) exposes the
	/// relation graph's cleanup cascade — removing every edge touching the
	/// entity in both directions — for application-driven relation teardown;
	/// no automatic graph-wide cleanup is claimed.
	///
	/// Wildcard iteration: relation traversal yields canonical edges; endpoint
	/// access is resolver-mediated. Both directions are available natively
	/// from the graph's bidirectional mirroring — outgoing edges per source
	/// (<see cref="RelationsOf"/>) and incoming edges per target (<see
	/// cref="RelationsTo"/>). There is no fake global join: resolving an
	/// endpoint is an explicit per-domain random access through the settled
	/// canonical resolution (full canonical validation, membership, and
	/// backend-truth liveness), and domain-local typed streams are not joined
	/// with relation traversal — an application composes batch access itself
	/// after resolving canonical references per domain.
	///
	/// Snapshot coverage: relation edges are universe-level state captured in
	/// universe snapshots and restored through the settled restore
	/// transaction (the directed edge set is the captured state; the mirrored
	/// incoming indexes are reconstructed deterministically from it).
	///
	/// Single-threaded contract: relations are driven from one thread, like
	/// the rest of the universe. Relation mutations are synchronous and are
	/// not structural commands, change records, or scheduled operations;
	/// resolution inside a scheduled operation body follows the operation's
	/// declared domain-access contract, exactly like any other cross-domain
	/// resolution call.
	/// </summary>
	public sealed partial class EntityUniverse
	{
		private readonly Dictionary<UniverseEntityRef, DirectedNamedGraphNode<UniverseEntityRef>> relationNodes =
			new Dictionary<UniverseEntityRef, DirectedNamedGraphNode<UniverseEntityRef>>();

		/// <summary>
		/// Adds a directed relation from the source canonical entity to the
		/// target canonical entity under the given key.
		///
		/// Both endpoints must be live canonical entities of this universe:
		/// an invalid reference, a reference from another universe, a retired
		/// (despawned) reference, or a reference whose domain entity was
		/// natively destroyed is rejected with false and writes nothing. A
		/// null or empty key is rejected. An existing edge under the same key
		/// is not replaced: the add reports false and the stored target is
		/// unchanged (the graph's duplicate rule — replacement is an explicit
		/// remove-then-add or the graph-level replace, not this surface).
		///
		/// On success the graph mirrors the edge onto the target's received
		/// relations, so <see cref="RelationsTo"/> reports it from the target
		/// side. Self-relations (source equals target) are permitted.
		/// </summary>
		/// <param name="source">The source canonical entity (live).</param>
		/// <param name="key">The relation key naming the edge on the source.</param>
		/// <param name="target">The target canonical entity (live).</param>
		/// <returns>
		/// True when the edge was added; false when rejected (disposed
		/// universe, empty key, an endpoint that is not a live canonical
		/// entity of this universe, or a duplicate key).
		/// </returns>
		public bool TryAddRelation(
			UniverseEntityRef source,
			string key,
			UniverseEntityRef target)
		{
			if (disposed)
				return false;

			if (string.IsNullOrEmpty(key))
				return false;

			if (!IsCanonicalAlive(source) || !IsCanonicalAlive(target))
				return false;

			var sourceNode = GetOrCreateRelationNode(source);

			if (sourceNode.HasRelation(key))
				return false;

			var targetNode = GetOrCreateRelationNode(target);

			return sourceNode.TryAddRelation(key, targetNode);
		}

		/// <summary>
		/// Removes the relation edge the source canonical entity holds under
		/// the given key, abandoning the mirrored received relation on the
		/// target.
		///
		/// Removal does not require endpoint liveness: an application can
		/// clean up edges of a despawned or stale source (keep-stale
		/// teardown). A null or empty key, an unknown source, or a missing
		/// edge reports false and writes nothing.
		/// </summary>
		/// <param name="source">The source canonical entity holding the edge.</param>
		/// <param name="key">The relation key naming the edge on the source.</param>
		/// <returns>
		/// True when the edge was removed; false when there was nothing to
		/// remove (disposed universe, empty key, unknown source, or missing
		/// edge).
		/// </returns>
		public bool TryRemoveRelation(
			UniverseEntityRef source,
			string key)
		{
			if (disposed)
				return false;

			if (string.IsNullOrEmpty(key))
				return false;

			if (!relationNodes.TryGetValue(source, out var node))
				return false;

			return node.TryRemoveRelation(key);
		}

		/// <summary>
		/// Queries the target canonical entity the source holds under the
		/// given key.
		///
		/// This is a graph query, not a liveness check: it reports the
		/// declared relation state, including edges whose target was
		/// despawned or natively destroyed after the add (keep-stale). Use
		/// <see cref="TryResolveRelation"/> for endpoint access that
		/// validates liveness through the cross-domain resolver.
		/// </summary>
		/// <param name="source">The source canonical entity.</param>
		/// <param name="key">The relation key naming the edge on the source.</param>
		/// <param name="target">
		/// The stored target canonical reference when the edge exists;
		/// <see cref="UniverseEntityRef.None"/> otherwise.
		/// </param>
		/// <returns>True when the edge exists in the graph.</returns>
		public bool TryGetRelation(
			UniverseEntityRef source,
			string key,
			out UniverseEntityRef target)
		{
			target = UniverseEntityRef.None;

			if (disposed)
				return false;

			if (string.IsNullOrEmpty(key))
				return false;

			if (!relationNodes.TryGetValue(source, out var node))
				return false;

			if (!node.TryGetRelation(key, out var targetNode))
				return false;

			target = targetNode.Contents;

			return true;
		}

		/// <summary>
		/// Resolves the target endpoint of a relation as a live domain entity:
		/// the source must be a live canonical entity of this universe, and
		/// the stored target must resolve in the named domain through the
		/// settled cross-domain resolution (full canonical validation,
		/// membership, and backend-truth liveness).
		///
		/// Resolution fails honestly at every boundary: a stale source (a
		/// recycled slot's old generation or a despawned entity), a missing
		/// edge, a retired target, a natively destroyed target, or a target
		/// without a membership in the named domain all report false with a
		/// null descriptor. An unknown domain is a programmer error and
		/// throws, like the other domain-addressed resolution calls.
		/// </summary>
		/// <param name="source">The source canonical entity (live).</param>
		/// <param name="key">The relation key naming the edge on the source.</param>
		/// <param name="domainId">The domain to resolve the target in.</param>
		/// <param name="descriptor">
		/// The resolved target descriptor when resolution succeeds; null
		/// otherwise.
		/// </param>
		/// <returns>True when the target resolved as a live entity in the domain.</returns>
		/// <exception cref="InvalidOperationException">
		/// <paramref name="domainId"/> is not a registered domain.
		/// </exception>
		public bool TryResolveRelation(
			UniverseEntityRef source,
			string key,
			int domainId,
			out IEntityDescriptor descriptor)
		{
			descriptor = null;

			if (disposed)
				return false;

			RequireDomain(domainId);

			if (!IsCanonicalAlive(source))
				return false;

			if (!TryGetRelation(source, key, out var target))
				return false;

			return TryResolveLive(target, domainId, out descriptor);
		}

		/// <summary>
		/// Cleans up every relation edge touching the given canonical entity,
		/// in both directions, through the relation graph's cleanup cascade:
		/// the entity's outgoing edges are removed and their mirrors abandoned
		/// on the targets, and the edges other entities hold toward it are
		/// removed from those sources. The entity's relation node is dropped
		/// afterwards, so a later add under the same reference starts from a
		/// fresh node.
		///
		/// Cleanup is explicit and application-driven: universe despawn does
		/// not invoke it (keep-stale-and-reject composes — stale edges remain
		/// queryable and fail resolution honestly until cleaned). Cleaning an
		/// entity whose edges already point at despawned or cleaned
		/// counterparties is valid: the cascade removes what still exists and
		/// reports true when the entity held relation state.
		/// </summary>
		/// <param name="entity">The canonical entity whose relations are cleaned up.</param>
		/// <returns>
		/// True when the entity held relation state that was cleaned up;
		/// false when it held none (disposed universe, never related, stale
		/// after a cleanup, or a foreign-universe reference).
		/// </returns>
		public bool TryCleanupRelations(
			UniverseEntityRef entity)
		{
			if (disposed)
				return false;

			if (!relationNodes.TryGetValue(entity, out var node))
				return false;

			node.Cleanup();
			relationNodes.Remove(entity);

			return true;
		}

		/// <summary>
		/// Enumerates the outgoing relation edges of one canonical entity as
		/// canonical edges (source, key, target). The wildcard shape of the
		/// relation surface: traversal yields canonical references, and
		/// endpoint access is resolver-mediated per domain — there is no
		/// join with domain-local storage and no fake global iteration over
		/// domain entities.
		///
		/// The enumeration reflects the graph between operations on the
		/// driving thread; it reports edges of stale sources as declared
		/// graph state (keep-stale). An unknown or foreign reference yields
		/// an empty enumeration.
		/// </summary>
		/// <param name="source">The source canonical entity.</param>
		/// <returns>The outgoing canonical edges of the source.</returns>
		public IEnumerable<UniverseRelationEdge> RelationsOf(
			UniverseEntityRef source)
		{
			if (disposed)
				yield break;

			if (!relationNodes.TryGetValue(source, out var node))
				yield break;

			foreach (var key in node.AllRelationKeys)
			{
				var targetNode = node.GetRelation(key);

				yield return new UniverseRelationEdge(source, key, targetNode.Contents);
			}
		}

		/// <summary>
		/// Enumerates the incoming relation edges of one canonical entity as
		/// canonical edges (source, key, target), through the graph's
		/// mirrored received relations: every entity that holds an edge
		/// toward the target is reported. Same wildcard shape and validity
		/// rules as <see cref="RelationsOf"/>.
		/// </summary>
		/// <param name="target">The target canonical entity.</param>
		/// <returns>The incoming canonical edges of the target.</returns>
		public IEnumerable<UniverseRelationEdge> RelationsTo(
			UniverseEntityRef target)
		{
			if (disposed)
				yield break;

			if (!relationNodes.TryGetValue(target, out var node))
				yield break;

			foreach (var received in node.RelationsReceived)
			{
				// Every mirror in this graph is created by the surface over
				// concrete nodes of this graph, so the source is always the
				// concrete node type; the graph module's documented cast
				// boundary for foreign implementations is unreachable here.
				var sourceNode = (DirectedNamedGraphNode<UniverseEntityRef>)received.Source;

				yield return new UniverseRelationEdge(sourceNode.Contents, received.Key, target);
			}
		}

		private DirectedNamedGraphNode<UniverseEntityRef> GetOrCreateRelationNode(
			UniverseEntityRef entity)
		{
			if (relationNodes.TryGetValue(entity, out var existing))
				return existing;

			var node = new DirectedNamedGraphNode<UniverseEntityRef>(
					CreateRelationRepository(),
					new List<RelationDTO<UniverseEntityRef>>())
			{
				Contents = entity
			};

			relationNodes[entity] = node;

			return node;
		}

		private static IRepository<string, IReadOnlyDirectedNamedGraphNode<UniverseEntityRef>> CreateRelationRepository()
		{
			return new RepositoryFactory(null)
				.BuildDictionaryRepository<string, IReadOnlyDirectedNamedGraphNode<UniverseEntityRef>>();
		}

		private static int CompareRelationEdges(
			UniverseRelationEdge left,
			UniverseRelationEdge right)
		{
			int byId = left.Source.Id.CompareTo(right.Source.Id);

			if (byId != 0)
				return byId;

			int byGeneration = left.Source.Generation.CompareTo(right.Source.Generation);

			if (byGeneration != 0)
				return byGeneration;

			return string.Compare(left.Key, right.Key, StringComparison.Ordinal);
		}

		/// <summary>
		/// Collects the captured relation state for the snapshot record: every
		/// directed edge of the graph, sorted by (source id, source
		/// generation, key ordinal) so captures of the same state are
		/// byte-identical. Mirrored received indexes are not captured — they
		/// are reconstructed deterministically from the edge set at restore.
		/// </summary>
		internal UniverseRelationEdge[] CollectRelationEdges()
		{
			var edges = new List<UniverseRelationEdge>();

			foreach (var pair in relationNodes)
			{
				var source = pair.Key;
				var node = pair.Value;

				foreach (var key in node.AllRelationKeys)
				{
					var targetNode = node.GetRelation(key);

					edges.Add(new UniverseRelationEdge(source, key, targetNode.Contents));
				}
			}

			edges.Sort(CompareRelationEdges);

			return edges.ToArray();
		}

		/// <summary>
		/// Rebuilds the relation graph from captured edges through the
		/// settled restore transaction: the graph is cleared, every captured
		/// edge is re-added verbatim (endpoint references are structural —
		/// liveness is not re-validated, so keep-stale edges survive a
		/// restore and fail resolution honestly against the restored state),
		/// and the mirrored received indexes are reconstructed in capture
		/// order.
		/// </summary>
		internal void RestoreRelationEdges(
			UniverseRelationEdge[] edges)
		{
			relationNodes.Clear();

			foreach (var edge in edges)
			{
				var sourceNode = GetOrCreateRelationNode(edge.Source);
				var targetNode = GetOrCreateRelationNode(edge.Target);

				sourceNode.TryAddRelation(edge.Key, targetNode);
			}
		}
	}
}