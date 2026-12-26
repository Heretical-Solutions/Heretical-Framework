using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// An effective-entity system template: it runs once for every entity that
	/// qualifies, including entities whose intrinsics qualify with no local
	/// components of their own. An entity with no local component qualifies
	/// through its intrinsic record; a local deviation qualifies through that
	/// deviation; a suppressed component does not qualify through the
	/// effective source.
	/// <para>
	/// Candidate discovery is the correctness-first cold path: an ordinary
	/// bound-only backend query collects the candidates, bindings whose pinned
	/// records do not resolve are excluded, the flyweight surface resolves
	/// effective presence and values, and every declared filter is evaluated
	/// per candidate. Each qualifying entity executes exactly once per run,
	/// in backend enumeration order or — when the builder requested
	/// deterministic ordering — ascending entity-reference identity order.
	/// </para>
	/// <para>
	/// This is the cold, low-frequency template path. The grouped, cached,
	/// record-primarily execution path is a later measured design and is not
	/// part of this surface. Template execution is a structural-stable
	/// operation: run it while the world's storage is stable, and declare its
	/// access through <see cref="BuildAccessDeclaration"/> when scheduling it
	/// through the universe's scheduled tick operations.
	/// </para>
	/// </summary>
	public sealed class FlyweightEffectiveEntityTemplate
	{
		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly FlyweightEntityAccess access;

		private readonly IIntrinsicRegistry registry;

		private readonly FlyweightTemplateFilter[] filters;

		private readonly bool orderByEntityId;

		private readonly bool needsEffectiveEntries;

		internal FlyweightEffectiveEntityTemplate(
			ArchECSEntityManager manager,
			FlyweightEntityAccess access,
			IIntrinsicRegistry registry,
			FlyweightTemplateFilter[] filters,
			bool orderByEntityId)
		{
			this.manager = manager;
			this.world = manager.World;
			this.access = access;
			this.registry = registry;
			this.filters = filters;
			this.orderByEntityId = orderByEntityId;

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
		/// The number of entities the template's filters qualify, counted by
		/// running the full discovery and evaluation. Structural mutation
		/// invalidates the result; call it while storage is stable.
		/// </summary>
		public int MatchCount()
		{
			return Execute(null);
		}

		/// <summary>
		/// Runs the template: every qualifying entity executes exactly once,
		/// in backend enumeration order or — when deterministic ordering was
		/// declared — ascending entity-reference identity order. The body
		/// reads through the supplied context (local values, record values,
		/// effective values and read-only effective views) and writes through
		/// the flyweight surface's controlled accessors. A body that throws is
		/// an execution failure: it propagates to the caller, and the run is
		/// not retried.
		/// </summary>
		/// <exception cref="ArgumentNullException"><paramref name="body"/> is null.</exception>
		public void Run(Action<EntityRef, FlyweightTemplateContext> body)
		{
			if (body == null)
				throw new ArgumentNullException(nameof(body));

			Execute(body);
		}

		/// <summary>
		/// Builds the universe scheduling declaration for this template: the
		/// declared domain reads the binding component and every component
		/// type the template's filters and predicates name, from every source
		/// (intrinsic-only readers are declared conservatively as readers of
		/// the named types until a profiled refinement justifies a narrower
		/// declaration). The template writes nothing and claims no structural
		/// state, so it conflicts with any operation writing the same type in
		/// the same domain — including a deviation writer of a type the
		/// template reads effectively — and is independent of operations whose
		/// declared access is disjoint.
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

		private int Execute(Action<EntityRef, FlyweightTemplateContext> body)
		{
			var nativeToRef = BuildNativeMap();
			var candidates = CollectCandidates(nativeToRef);

			if (orderByEntityId)
				candidates.Sort(CompareByIdentity);

			FlyweightTemplateContext context = body == null
				? null
				: new FlyweightTemplateContext(manager, world, access, registry);

			int matched = 0;

			foreach (var candidate in candidates)
			{
				var evaluation = new FlyweightFilterEvaluation
				{
					World = world,
					Native = candidate.Native,
					EntityRef = candidate.EntityRef,
					Binding = candidate.Binding,
					Registry = registry,
					Access = access,
					EffectiveEntries = needsEffectiveEntries
						? BuildEffectiveEntries(candidate.EntityRef)
						: null
				};

				if (!Matches(evaluation))
					continue;

				matched++;
				body?.Invoke(candidate.EntityRef, context);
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

		private List<Candidate> CollectCandidates(Dictionary<Entity, EntityRef> nativeToRef)
		{
			var description = new QueryDescription();
			description.WithAll<FlyweightBinding>();

			var candidates = new List<Candidate>();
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
					if (!registry.TryResolve(binding.Record, out _))
						continue;

					candidates.Add(new Candidate(native, entityRef, binding));
				}
			}

			return candidates;
		}

		private bool Matches(FlyweightFilterEvaluation evaluation)
		{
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

		private IReadOnlyDictionary<Type, FlyweightInspectionEntry> BuildEffectiveEntries(EntityRef entityRef)
		{
			var entries = new Dictionary<Type, FlyweightInspectionEntry>();

			if (!access.TryInspect(entityRef, out var inspection))
				return entries;

			foreach (var entry in inspection.Entries)
				entries[entry.ComponentType] = entry;

			return entries;
		}

		private static int CompareByIdentity(Candidate left, Candidate right)
		{
			int comparison = left.EntityRef.Id.CompareTo(right.EntityRef.Id);

			if (comparison != 0)
				return comparison;

			return left.EntityRef.Generation.CompareTo(right.EntityRef.Generation);
		}

		private readonly struct Candidate
		{
			public readonly Entity Native;

			public readonly EntityRef EntityRef;

			public readonly FlyweightBinding Binding;

			public Candidate(Entity native, EntityRef entityRef, FlyweightBinding binding)
			{
				Native = native;
				EntityRef = entityRef;
				Binding = binding;
			}
		}
	}
}