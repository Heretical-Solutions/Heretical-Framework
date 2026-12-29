using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// A grouped intrinsic-entity system template: bound entities are grouped
	/// by the intrinsic record they carry, the pure shared result is computed
	/// once per distinct record group actually used by matching entities, and
	/// the combine phase applies the per-entity result to every qualifying
	/// entity of each group. It is the grouped, cached execution path over the
	/// same bound-candidate discovery, filters, and controlled accessor reads
	/// as the effective-entity template — the same qualifying entities and the
	/// same per-entity results, proven equivalent to the per-entity path.
	/// <para>
	/// Execution uses two derived, non-owning caches over the binding surface's
	/// monotonic structural epoch: the group index (record reference to bound
	/// candidate entities) and the match cache (per-group candidates with their
	/// build-time filter qualification and local presence facts). Both hold
	/// generation-safe references and entity handles — never leases, record
	/// content, or effective values — so they never extend a record's lifetime
	/// and a cached record retires when no lease or binding holds it. An epoch
	/// stamped cache cannot resolve after a structural change, a record
	/// retirement, or a snapshot restore: the surface advances its epoch on
	/// every tracked mutation and at the restore's lease-rebuild point, and the
	/// epoch never decreases, so a stale cache can never alias a post-restore
	/// slot. Within a fresh cache, enumeration still revalidates the cheap
	/// untracked facts — entity liveness, per-group record resolution, and
	/// local component presence — so the grouped path stays equivalent to the
	/// per-entity path across entity death and ordinary local component
	/// PRESENCE changes; a local-source value predicate's qualification is
	/// sampled at cache build and is not re-evaluated until the structural
	/// epoch advances (a value-only local write does not advance it), so
	/// value-predicate results converge on the next surface mutation rather
	/// than instantly. Raw writes that bypass the flyweight surface are
	/// outside the supported mutation contract.
	/// </para>
	/// <para>
		/// The shared phase runs once per record group used by a matching
		/// entity, entirely before any combine call: it consumes no per-entity
		/// state, entity-order RNG, or per-entity side effects, and depends
		/// only on the intrinsic record and explicitly versioned tick-global
		/// inputs. The combine phase owns entity events and effects and
		/// preserves the ordinary per-entity read semantics through
		/// <see cref="FlyweightTemplateContext"/>. Execution order is the
		/// declared stable re-grouped order: groups by intrinsic definition
		/// identity and revision, entities within a group by ascending
		/// entity-reference identity — never by backend chunk layout or
		/// dictionary enumeration. Order-sensitive shared computation must keep
		/// the per-entity path.
	/// </para>
	/// <para>
	/// Template execution is a structural-stable operation: run it while the
	/// world's storage is stable, and declare its access through
	/// <see cref="BuildAccessDeclaration"/> when scheduling it through the
	/// universe's scheduled tick operations. The caches are single-consumer
	/// derived state: one template instance executes on one thread, and its
	/// cache statistics are not synchronized.
	/// </para>
	/// </summary>
	/// <typeparamref name="TSharedResult">The pure shared result's type.</typeparamref>
	public sealed class FlyweightIntrinsicGroupTemplate<TSharedResult>
	{
		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly FlyweightEntityAccess access;

		private readonly IIntrinsicRegistry registry;

		private readonly FlyweightTemplateFilter[] filters;

		private readonly Type[] localRevalidationTypes;

		private readonly Func<IntrinsicRef, TSharedResult> shared;

		private readonly bool needsEffectiveEntries;

		private readonly FlyweightGroupIndex groupIndex = new FlyweightGroupIndex();

		private readonly FlyweightMatchCache matchCache = new FlyweightMatchCache();

		private long groupIndexRebuildCount;

		private long matchCacheHitCount;

		private long matchCacheMissCount;

		internal FlyweightIntrinsicGroupTemplate(
			ArchECSEntityManager manager,
			FlyweightEntityAccess access,
			IIntrinsicRegistry registry,
			FlyweightTemplateFilter[] filters,
			Type[] localRevalidationTypes,
			Func<IntrinsicRef, TSharedResult> shared)
		{
			this.manager = manager;
			this.world = manager.World;
			this.access = access;
			this.registry = registry;
			this.filters = filters;
			this.localRevalidationTypes = localRevalidationTypes;
			this.shared = shared;

			foreach (var filter in filters)
			{
				if (filter.Source == EFlyweightFilterSource.Effective && filter.FiltersMatchSet)
				{
					needsEffectiveEntries = true;
					break;
				}
			}
		}

		/// <summary>
		/// The number of times the group index was (re)built: once for the
		/// first run and once for every run that observed a stale index. The
		/// index is rebuilt whenever the binding surface's structural epoch
		/// advanced since it was built — any tracked binding, deviation,
		/// suppression, materialize, reset, reconciliation, or restore mutation.
		/// </summary>
		public long GroupIndexRebuildCount => groupIndexRebuildCount;

		/// <summary>
		/// The number of runs that found both caches fresh (no rebuild): the
		/// steady-state hit count of the grouped hot path. Hit and miss counts
		/// are per run of <see cref="Run"/> or <see cref="MatchCount"/>.
		/// </summary>
		public long MatchCacheHitCount => matchCacheHitCount;

		/// <summary>
		/// The number of runs that found a stale cache and rebuilt it: the
		/// first run and every run after a structural change or restore.
		/// </summary>
		public long MatchCacheMissCount => matchCacheMissCount;

		/// <summary>
		/// The number of entities the template's filters qualify, counted by
		/// running the grouped discovery, cache maintenance, and revalidation.
		/// Structural mutation invalidates the caches; call it while storage is
		/// stable.
		/// </summary>
		public int MatchCount()
		{
			return Execute(null);
		}

		/// <summary>
		/// Runs the grouped template: every qualifying entity executes exactly
		/// once per run, in the declared stable re-grouped order — groups by
		/// intrinsic definition identity and revision, entities within a group
		/// by ascending entity-reference identity. The combine callback receives
		/// the entity, the group's pure shared result (computed once per group,
		/// before any combine call), and the controlled read context; it owns
		/// entity events and effects. A callback that throws is an execution
		/// failure: it propagates to the caller, and the run is not retried.
		/// </summary>
		/// <exception cref="ArgumentNullException"><paramref name="combine"/> is null.</exception>
		public int Run(Action<EntityRef, TSharedResult, FlyweightTemplateContext> combine)
		{
			if (combine == null)
				throw new ArgumentNullException(nameof(combine));

			return Execute(combine);
		}

		/// <summary>
		/// Builds the universe scheduling declaration for this template: the
		/// declared domain reads the binding component and every component
		/// type the template's filters and predicates name, from every source
		/// (declared conservatively as readers of the named types until a
		/// profiled refinement justifies a narrower declaration). The template
		/// writes nothing and claims no structural state, so it conflicts with
		/// any operation writing the same type in the same domain — including a
		/// deviation writer of a type the template reads effectively — and is
		/// independent of operations whose declared access is disjoint.
		/// </summary>
		public UniverseAccessDeclaration BuildAccessDeclaration(int domainId)
		{
			var readTypes = new List<Type> { typeof(FlyweightBinding) };

			foreach (var filter in filters)
			{
				foreach (var componentType in filter.Types)
				{
					if (!readTypes.Contains(componentType))
						readTypes.Add(componentType);
				}
			}

			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, readTypes.ToArray(), null) },
				touchesStructural: false);
		}

		private int Execute(Action<EntityRef, TSharedResult, FlyweightTemplateContext> combine)
		{
			EnsureCaches();
			return ExecuteGrouped(combine);
		}

		private void EnsureCaches()
		{
			ulong epoch = access.StructuralEpoch;

			bool fresh =
				groupIndex.IsBuilt &&
				matchCache.IsBuilt &&
				groupIndex.StructuralEpoch == epoch &&
				matchCache.StructuralEpoch == epoch;

			if (fresh)
			{
				matchCacheHitCount++;
				return;
			}

			matchCacheMissCount++;

			if (!groupIndex.IsBuilt || groupIndex.StructuralEpoch != epoch)
				RebuildGroupIndex(epoch);

			if (!matchCache.IsBuilt || matchCache.StructuralEpoch != epoch)
				RebuildMatchCache(epoch);
		}

		private void RebuildGroupIndex(ulong epoch)
		{
			var nativeToRef = BuildNativeMap();

			var groupsByRecord = new Dictionary<IntrinsicRef, FlyweightRecordGroup>();

			var description = new QueryDescription();
			description.WithAll<FlyweightBinding>();

			var query = world.Query(description);
			var enumerator = query.GetEnumerator();

			while (enumerator.MoveNext())
			{
				var chunk = enumerator.Current;

				for (int i = 0; i < chunk.Count; i++)
				{
					var native = chunk.Entity(i);

					if (!nativeToRef.TryGetValue(native, out var entityRef))
						continue;

					var binding = world.Get<FlyweightBinding>(native);

					// The binding requirement is Required: a binding whose
					// pinned record does not resolve is excluded, never
					// silently treated as a match or as absence.
					if (!registry.TryResolve(binding.Record, out var recordInfo))
						continue;

					if (!groupsByRecord.TryGetValue(binding.Record, out var group))
					{
						group = new FlyweightRecordGroup
						{
							Record = binding.Record,
							DefinitionId = recordInfo.DefinitionId,
							Revision = recordInfo.Revision
						};

						groupsByRecord[binding.Record] = group;
					}

					group.Members.Add(new FlyweightGroupMember
					{
						Ref = entityRef,
						Native = native
					});
				}
			}

			var groups = new List<FlyweightRecordGroup>(groupsByRecord.Values);

			groups.Sort(CompareGroups);

			foreach (var group in groups)
				group.Members.Sort(CompareMembers);

			groupIndex.Groups = groups;
			groupIndex.StructuralEpoch = epoch;
			groupIndex.IsBuilt = true;
			groupIndexRebuildCount++;
		}

		private void RebuildMatchCache(ulong epoch)
		{
			var groups = new List<FlyweightMatchCacheGroup>(groupIndex.Groups.Count);

			foreach (var indexGroup in groupIndex.Groups)
			{
				var cacheGroup = new FlyweightMatchCacheGroup
				{
					Record = indexGroup.Record
				};

				foreach (var member in indexGroup.Members)
				{
					var entry = new FlyweightMatchCacheEntry
					{
						Member = member,
						QualifiedAtBuild = EvaluateMember(member),
						LocalPresenceAtBuild = CaptureLocalPresence(member)
					};

					cacheGroup.Entries.Add(entry);
				}

				groups.Add(cacheGroup);
			}

			matchCache.Groups = groups;
			matchCache.StructuralEpoch = epoch;
			matchCache.IsBuilt = true;
		}

		private int ExecuteGrouped(Action<EntityRef, TSharedResult, FlyweightTemplateContext> combine)
		{
			// The cache and its group list are rebuilt together at one epoch,
			// so the two group lists are parallel: index group i and cache
			// group i name the same record in the same stable order.
			int groupCount = groupIndex.Groups.Count;
			var sharedResults = new TSharedResult[groupCount];
			var groupActive = new bool[groupCount];

			// The shared phase runs entirely before any combine call: for each
			// group in stable order, the group's record must still resolve (a
			// record retired since the last rebuild no longer supplies its
			// members — the non-owning index revalidates at enumeration) and
			// the group must still be used by a matching entity: a live
			// candidate that qualified at build time, or a live candidate
			// whose local presence facts changed (its cached qualification can
			// no longer be trusted, so the group may be used). A group that
			// fails either check is skipped: its shared result is never
			// computed and none of its entities combine. A group whose members
			// all changed local presence but all re-filter out may compute its
			// shared result once without any combine observing it — a bounded,
			// documented approximation of strict usage.
			for (int g = 0; g < groupCount; g++)
			{
				var group = groupIndex.Groups[g];

				if (!registry.TryResolve(group.Record, out _))
					continue;

				bool groupUsed = false;

				foreach (var entry in matchCache.Groups[g].Entries)
				{
					if (!IsLive(entry.Member.Ref))
						continue;

					if (entry.QualifiedAtBuild
						|| (localRevalidationTypes.Length > 0 && !LocalPresenceUnchanged(entry)))
					{
						groupUsed = true;
						break;
					}
				}

				if (!groupUsed)
					continue;

				sharedResults[g] = shared(group.Record);
				groupActive[g] = true;
			}

			FlyweightTemplateContext context = combine == null
				? null
				: new FlyweightTemplateContext(manager, world, access, registry);

			int matched = 0;

			for (int g = 0; g < groupCount; g++)
			{
				if (!groupActive[g])
					continue;

				foreach (var entry in matchCache.Groups[g].Entries)
				{
					// Enumeration revalidates the cheap untracked facts: an
					// entity destroyed without a flyweight-surface operation,
					// and an ordinary local component added or removed without
					// one, change the match set without advancing the epoch.
					if (!IsLive(entry.Member.Ref))
						continue;

					bool qualified = entry.QualifiedAtBuild;

					if (localRevalidationTypes.Length > 0 && !LocalPresenceUnchanged(entry))
						qualified = EvaluateMember(entry.Member);

					if (!qualified)
						continue;

					matched++;
					combine?.Invoke(entry.Member.Ref, sharedResults[g], context);
				}
			}

			return matched;
		}

		private Dictionary<Entity, EntityRef> BuildNativeMap()
		{
			var map = new Dictionary<Entity, EntityRef>();

			foreach (var reference in manager.AllRefs)
			{
				if (!manager.TryGetEntity(reference, out var descriptor))
					continue;

				if (descriptor is ArchECSEntityDescriptor ecs && ecs.IsAlive)
					map[ecs.Entity] = reference;
			}

			return map;
		}

		private bool EvaluateMember(FlyweightGroupMember member)
		{
			var binding = world.Get<FlyweightBinding>(member.Native);

			var evaluation = new FlyweightFilterEvaluation
			{
				World = world,
				Native = member.Native,
				EntityRef = member.Ref,
				Binding = binding,
				Registry = registry,
				Access = access,
				EffectiveEntries = needsEffectiveEntries
					? BuildEffectiveEntries(member.Ref)
					: null
			};

			foreach (var filter in filters)
			{
				if (!filter.FiltersMatchSet)
					continue;

				if (filter.Predicate != null)
				{
					if (!filter.Predicate.Matches(evaluation))
						return false;
				}
				else if (!filter.MatchesPresence(evaluation))
				{
					return false;
				}
			}

			return true;
		}

		private bool[] CaptureLocalPresence(FlyweightGroupMember member)
		{
			if (localRevalidationTypes.Length == 0)
				return Array.Empty<bool>();

			var presence = new bool[localRevalidationTypes.Length];

			for (int i = 0; i < presence.Length; i++)
				presence[i] = world.Has(member.Native, localRevalidationTypes[i]);

			return presence;
		}

		private bool LocalPresenceUnchanged(FlyweightMatchCacheEntry entry)
		{
			for (int i = 0; i < localRevalidationTypes.Length; i++)
			{
				if (world.Has(entry.Member.Native, localRevalidationTypes[i]) != entry.LocalPresenceAtBuild[i])
					return false;
			}

			return true;
		}

		private IReadOnlyDictionary<Type, FlyweightInspectionEntry> BuildEffectiveEntries(EntityRef entityRef)
		{
			var entries = new Dictionary<Type, FlyweightInspectionEntry>();

			if (!access.TryInspect(entityRef, out var inspection))
				return entries;

			foreach (var entry in inspection.Entries)
				entries[entry.ComponentType] = entry;

			return entries;
		}

		private bool IsLive(EntityRef entityRef)
		{
			if (!manager.TryGetEntity(entityRef, out var descriptor))
				return false;

			return descriptor is ArchECSEntityDescriptor ecs && ecs.IsAlive;
		}

		private static int CompareGroups(FlyweightRecordGroup left, FlyweightRecordGroup right)
		{
			int comparison = string.CompareOrdinal(left.DefinitionId.Value, right.DefinitionId.Value);

			if (comparison != 0)
				return comparison;

			comparison = left.Revision.CompareTo(right.Revision);

			if (comparison != 0)
				return comparison;

			return left.Record.Slot.CompareTo(right.Record.Slot);
		}

		private static int CompareMembers(FlyweightGroupMember left, FlyweightGroupMember right)
		{
			int comparison = left.Ref.Id.CompareTo(right.Ref.Id);

			if (comparison != 0)
				return comparison;

			return left.Ref.Generation.CompareTo(right.Ref.Generation);
		}
	}
}