using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Declares an intrinsic-record system template: the template that
	/// computes a pure shared result once per record actually used by matching
	/// entities — not once per registry entry — and then combines that result
	/// with each matching entity in ordinary entity iteration order. The
	/// template never implicitly executes once per bound entity, and the
	/// shared phase never sees per-entity deviations.
	/// <para>
	/// Matching is intrinsic-source only: an entity matches when its bound
	/// record supplies the declared types, regardless of local deviation or
	/// suppression. Candidate discovery is the same bound-only cold path as
	/// the effective-entity template.
	/// </para>
	/// <para>
	/// The shared phase is a purity contract: it depends only on the intrinsic
	/// record and explicitly versioned tick-global inputs. It must not consume
	/// per-entity state, entity-order-dependent randomness, or emit per-entity
	/// side effects. The combine phase preserves ordinary entity iteration
	/// order and is responsible for entity events and effects.
	/// </para>
	/// </summary>
	public sealed class FlyweightIntrinsicRecordTemplateBuilder
	{
		private readonly ArchECSEntityManager manager;

		private readonly IIntrinsicRegistry registry;

		private readonly List<FlyweightTemplateFilter> filters =
			new List<FlyweightTemplateFilter>();

		/// <summary>
		/// Creates a builder over one entity manager and the intrinsic registry
		/// its bindings resolve in. Null arguments are programmer errors and
		/// throw.
		/// </summary>
		public FlyweightIntrinsicRecordTemplateBuilder(
			ArchECSEntityManager manager,
			IIntrinsicRegistry registry)
		{
			if (manager == null)
				throw new ArgumentNullException(nameof(manager));

			if (registry == null)
				throw new ArgumentNullException(nameof(registry));

			this.manager = manager;
			this.registry = registry;
		}

		/// <summary>
		/// Requires every named type to be supplied by the bound shared record,
		/// ignoring local deviation and suppression. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicRecordTemplateBuilder IntrinsicAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterCardinality.All, types);
			return this;
		}

		/// <summary>
		/// Requires at least one named type to be supplied by the bound shared
		/// record; an empty type set imposes no type restriction. Every type
		/// must be registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicRecordTemplateBuilder IntrinsicAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterCardinality.Any, types);
			return this;
		}

		/// <summary>
		/// Requires no named type to be supplied by the bound shared record; an
		/// empty type set is vacuously satisfied. Every type must be registered
		/// in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicRecordTemplateBuilder IntrinsicNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterCardinality.None, types);
			return this;
		}

		/// <summary>
		/// Declares the pure shared phase: called once per record actually used
		/// by matching entities, in first-use order, before any combine call.
		/// The phase depends only on the intrinsic record and explicitly
		/// versioned tick-global inputs supplied by the caller; it must not
		/// consume per-entity state, entity-order-dependent randomness, or emit
		/// per-entity side effects.
		/// </summary>
		/// <typeparamref name="TSharedResult">The shared result type.</typeparamref>
		/// <exception cref="ArgumentNullException"><paramref name="sharedPhase"/> is null.</exception>
		public FlyweightIntrinsicRecordTemplate<TSharedResult> Shared<TSharedResult>(
			Func<IntrinsicRef, TSharedResult> sharedPhase)
		{
			if (sharedPhase == null)
				throw new ArgumentNullException(nameof(sharedPhase));

			return new FlyweightIntrinsicRecordTemplate<TSharedResult>(
				manager,
				registry,
				filters.ToArray(),
				sharedPhase);
		}

		private void AddFilter(EFlyweightFilterCardinality cardinality, Type[] types)
		{
			if (types == null)
				types = Array.Empty<Type>();

			var normalized = new List<Type>(types.Length);

			foreach (var componentType in types)
			{
				if (componentType == null)
					throw new ArgumentException(
						"A filter's component-type list contains a null type.",
						nameof(types));

				if (!normalized.Contains(componentType))
					normalized.Add(componentType);

				if (!registry.TryGetComponentId(componentType, out _))
					throw new ArgumentException(
						$"Component type '{componentType}' is not registered in the intrinsic " +
						"registry; intrinsic-record filters require registered component types.",
						nameof(types));
			}

			filters.Add(new FlyweightTemplateFilter(
				EFlyweightFilterSource.Intrinsic,
				cardinality,
				normalized.ToArray(),
				null));
		}
	}

	/// <summary>
	/// An intrinsic-record system template: the pure shared result is computed
	/// once per record actually used by matching entities — records no matching
	/// entity uses are never computed — and then every matching entity is
	/// combined with its record's shared result in ordinary entity iteration
	/// order.
	/// <para>
	/// Execution order: discovery collects bound, resolving candidates in
	/// backend enumeration order; the shared phase runs once per distinct used
	/// record in first-use order, entirely before any combine call; the
	/// combine phase then runs once per matching entity in discovery order.
	/// Each matching entity executes exactly once per run.
	/// </para>
	/// </summary>
	/// <typeparamref name="TSharedResult">The shared result type.</typeparamref>
	public sealed class FlyweightIntrinsicRecordTemplate<TSharedResult>
	{
		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly IIntrinsicRegistry registry;

		private readonly FlyweightTemplateFilter[] filters;

		private readonly Func<IntrinsicRef, TSharedResult> sharedPhase;

		internal FlyweightIntrinsicRecordTemplate(
			ArchECSEntityManager manager,
			IIntrinsicRegistry registry,
			FlyweightTemplateFilter[] filters,
			Func<IntrinsicRef, TSharedResult> sharedPhase)
		{
			this.manager = manager;
			this.world = manager.World;
			this.registry = registry;
			this.filters = filters;
			this.sharedPhase = sharedPhase;
		}

		/// <summary>
		/// Runs the template and returns the number of matching entities: the
		/// shared phase computes the result for every distinct used record
		/// exactly once, then the combine phase runs once per matching entity
		/// in ordinary entity iteration order. A phase that throws is an
		/// execution failure: it propagates to the caller, and the run is not
		/// retried.
		/// </summary>
		/// <exception cref="ArgumentNullException"><paramref name="combine"/> is null.</exception>
		public int Run(Action<EntityRef, TSharedResult> combine)
		{
			if (combine == null)
				throw new ArgumentNullException(nameof(combine));

			var nativeToRef = BuildNativeMap();
			var candidates = CollectCandidates(nativeToRef);

			// Phase 1: the pure shared phase, once per distinct record actually
			// used by matching entities, in first-use order — records no
			// matching entity uses are never computed.
			var shared = new Dictionary<IntrinsicRef, TSharedResult>();

			foreach (var candidate in candidates)
			{
				if (!Matches(candidate))
					continue;

				if (!shared.ContainsKey(candidate.Binding.Record))
					shared[candidate.Binding.Record] = sharedPhase(candidate.Binding.Record);
			}

			// Phase 2: the combine phase, once per matching entity, preserving
			// ordinary entity iteration order; entity events and effects live
			// here, never in the shared phase.
			int matched = 0;

			foreach (var candidate in candidates)
			{
				if (!Matches(candidate))
					continue;

				matched++;
				combine(candidate.EntityRef, shared[candidate.Binding.Record]);
			}

			return matched;
		}

		/// <summary>
		/// Builds the universe scheduling declaration for this template: the
		/// declared domain reads the binding component and every component
		/// type the template's intrinsic filters name. The shared phase reads
		/// records through the registry, which the declared binding read
		/// covers; the template writes nothing and claims no structural state.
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

		private bool Matches(Candidate candidate)
		{
			var evaluation = new FlyweightFilterEvaluation
			{
				World = world,
				Native = candidate.Native,
				EntityRef = candidate.EntityRef,
				Binding = candidate.Binding,
				Registry = registry,
				Access = null,
				EffectiveEntries = null
			};

			foreach (var filter in filters)
			{
				if (!filter.FiltersMatchSet)
					continue;

				if (!filter.MatchesPresence(evaluation))
					return false;
			}

			return true;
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

					if (!registry.TryResolve(binding.Record, out _))
						continue;

					candidates.Add(new Candidate(native, entityRef, binding));
				}
			}

			return candidates;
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