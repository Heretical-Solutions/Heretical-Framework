using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Builds a grouped intrinsic-entity template: entities are grouped by the
	/// intrinsic record they are bound to, the pure shared result is computed
	/// once per distinct used record group, and the combine phase applies the
	/// per-entity result to every qualifying entity of each group. The filter
	/// surface composes the same explicit local/intrinsic/effective sources,
	/// All/Any/None cardinalities, optional outputs, and typed value predicates
	/// as the effective-entity template builder; the grouped template is the
	/// grouped, cached execution path over the same candidate discovery, not a
	/// separate framework.
	/// <para>
	/// Two declarations are required before the template is built: the binding
	/// requirement (<see cref="RequireBinding"/> — candidates are entities
	/// carrying a binding whose pinned record resolves, the only binding
	/// requirement in this initial surface) and the stable group order
	/// (<see cref="StableGroupOrder"/> — grouping changes iteration order, so
	/// the application must deliberately choose the stable re-grouped order:
	/// groups in stable intrinsic definition/revision identity order, entities
	/// within a group in ascending entity-reference identity order). Systems
	/// whose shared computation is order-sensitive must keep the ordinary
	/// per-entity iteration order instead of this grouped path.
	/// </para>
	/// <para>
	/// Template execution is a structural-stable operation: run it while the
	/// world's storage is stable, and declare its access through
	/// <see cref="FlyweightIntrinsicGroupTemplate{TSharedResult}.BuildAccessDeclaration"/>
	/// when scheduling it through the universe's scheduled tick operations.
	/// </para>
	/// </summary>
	public sealed class FlyweightIntrinsicGroupTemplateBuilder
	{
		private readonly ArchECSEntityManager manager;

		private readonly FlyweightEntityAccess access;

		private readonly IIntrinsicRegistry registry;

		private readonly List<FlyweightTemplateFilter> filters =
			new List<FlyweightTemplateFilter>();

		private readonly List<Type> localRevalidationTypes =
			new List<Type>();

		private bool bindingRequired;

		private bool stableGroupOrderDeclared;

		/// <summary>
		/// Creates a builder over one entity manager, its flyweight surface,
		/// and the intrinsic registry the surface resolves records in. Null
		/// arguments are programmer errors and throw.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder(
			ArchECSEntityManager manager,
			FlyweightEntityAccess access,
			IIntrinsicRegistry registry)
		{
			this.manager = manager ?? throw new ArgumentNullException(nameof(manager));
			this.access = access ?? throw new ArgumentNullException(nameof(access));
			this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
		}

		/// <summary>
		/// Declares the binding requirement: candidates are entities carrying
		/// a binding whose pinned record resolves in the registry. This is the
		/// only binding requirement in this initial surface; a template built
		/// without this declaration is rejected, because bound/unbound union
		/// candidate discovery is a later explicit design.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder RequireBinding()
		{
			bindingRequired = true;
			return this;
		}

		/// <summary>
		/// Declares the stable re-grouped execution order: the grouped path
		/// changes iteration order, so it is only allowed when the application
		/// deliberately chooses the stable re-grouped order — groups ordered by
		/// stable intrinsic definition identity and revision, entities within a
		/// group ordered by ascending entity-reference identity, never by
		/// backend chunk layout or dictionary enumeration. A template built
		/// without this declaration is rejected.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder StableGroupOrder()
		{
			stableGroupOrderDeclared = true;
			return this;
		}

		/// <summary>
		/// Requires every named local component type to be present in local
		/// storage (a deviation or a local extra counts; the bound record is
		/// irrelevant). Any type is acceptable, registered or not.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder LocalAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named local component type to be present; an
		/// empty type set imposes no type restriction.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder LocalAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named local component type to be present; an empty type
		/// set is vacuously satisfied.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder LocalNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.None, types, null);
			return this;
		}

		/// <summary>
		/// Requires every named type to be supplied by the bound shared
		/// record, ignoring local deviation and suppression. Every type must
		/// be registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder IntrinsicAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named type to be supplied by the bound shared
		/// record; an empty type set imposes no type restriction. Every type
		/// must be registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder IntrinsicAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named type to be supplied by the bound shared record;
		/// an empty type set is vacuously satisfied. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder IntrinsicNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.None, types, null);
			return this;
		}

		/// <summary>
		/// Requires every named type to have a present effective value: a
		/// local deviation, or an unsuppressed intrinsic record value. A
		/// suppressed type is absent for the effective source even when the
		/// record supplies it. Every type must be registered in the intrinsic
		/// registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder EffectiveAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named type to have a present effective value;
		/// an empty type set imposes no type restriction. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder EffectiveAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named type to have a present effective value: explicit
		/// suppression counts as absence, and so does a type supplied from
		/// nowhere. Every type must be registered in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder EffectiveNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.None, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named local types as optional outputs: the combine
		/// phase may read their value and absence, but the filter never
		/// restricts the match set. OptionalOutput is not another name for
		/// Any.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder OptionalLocalOutput(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.OptionalOutput, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named record-supplied types as optional outputs: the
		/// combine phase may read the record's value and absence, but the
		/// filter never restricts the match set. Every type must be registered
		/// in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder OptionalIntrinsicOutput(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.OptionalOutput, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named types as optional effective outputs: the combine
		/// phase may read the effective value, source, and absence, but the
		/// filter never restricts the match set. Every type must be registered
		/// in the intrinsic registry.
		/// </summary>
		public FlyweightIntrinsicGroupTemplateBuilder OptionalEffectiveOutput(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.OptionalOutput, types, null);
			return this;
		}

		/// <summary>
		/// Declares a typed value predicate over the selected source: the
		/// selected source must hold a present value of the type and the
		/// predicate must accept it. A value predicate over an absent
		/// component does not match. Local-source predicates accept any
		/// component type; intrinsic and effective predicates require the type
		/// to be registered in the intrinsic registry.
		/// </summary>
		/// <typeparamref name="T">The predicate's component type.</typeparamref>
		/// <exception cref="ArgumentNullException"><paramref name="predicate"/> is null.</exception>
		/// <exception cref="ArgumentException">
		/// The source is intrinsic or effective and the component type is not
		/// registered in the intrinsic registry.
		/// </exception>
		public FlyweightIntrinsicGroupTemplateBuilder Where<T>(
			EFlyweightFilterSource source,
			Func<T, bool> predicate)
		{
			if (predicate == null)
				throw new ArgumentNullException(nameof(predicate));

			uint componentId = 0;

			if (source == EFlyweightFilterSource.Intrinsic
				|| source == EFlyweightFilterSource.Effective)
			{
				if (!registry.TryGetComponentId(typeof(T), out componentId))
					throw new ArgumentException(
						$"Component type '{typeof(T)}' is not registered in the intrinsic registry; " +
						"intrinsic and effective predicates require registered component types.",
						nameof(source));
			}

			AddFilter(
				source,
				EFlyweightFilterCardinality.All,
				new[] { typeof(T) },
				new FlyweightTypedPredicateFilter<T>(source, predicate, componentId));

			return this;
		}

		/// <summary>
		/// Declares the pure shared phase and builds the grouped template: the
		/// shared result is computed once per distinct record group actually
		/// used by matching entities — not once per entity and not once per
		/// registry entry — entirely before any combine call, so the shared
		/// phase structurally cannot observe per-entity state. The shared
		/// phase depends only on the intrinsic record and explicitly versioned
		/// tick-global inputs; it consumes no per-entity state and performs no
		/// per-entity side effects. Throws when the binding requirement or the
		/// stable group order was not declared, when the shared phase is null,
		/// or when no filter is declared.
		/// </summary>
		/// <typeparamref name="TSharedResult">The shared result's type.</typeparamref>
		/// <exception cref="ArgumentNullException"><paramref name="shared"/> is null.</exception>
		/// <exception cref="InvalidOperationException">
		/// <see cref="RequireBinding"/>, <see cref="StableGroupOrder"/>, or any
		/// filter was not declared.
		/// </exception>
		public FlyweightIntrinsicGroupTemplate<TSharedResult> Shared<TSharedResult>(
			Func<IntrinsicRef, TSharedResult> shared)
		{
			if (shared == null)
				throw new ArgumentNullException(nameof(shared));

			if (!bindingRequired)
				throw new InvalidOperationException(
					"The binding requirement must be declared with RequireBinding before the " +
					"grouped template is built: this surface discovers bound candidates only, " +
					"and bound/unbound union queries are a later explicit design.");

			if (!stableGroupOrderDeclared)
				throw new InvalidOperationException(
					"The stable group order must be declared with StableGroupOrder before the " +
					"grouped template is built: grouping changes iteration order, so it is only " +
					"allowed when the application deliberately chooses the stable re-grouped " +
					"order (definition identity and revision, then entity-reference identity).");

			if (filters.Count == 0)
				throw new InvalidOperationException(
					"The grouped template requires at least one filter: an unfiltered grouped " +
					"template would execute every bound entity of every record group.");

			return new FlyweightIntrinsicGroupTemplate<TSharedResult>(
				manager,
				access,
				registry,
				filters.ToArray(),
				localRevalidationTypes.ToArray(),
				shared);
		}

		private void AddFilter(
			EFlyweightFilterSource source,
			EFlyweightFilterCardinality cardinality,
			Type[] types,
			FlyweightPredicateFilter predicate)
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
			}

			if (source == EFlyweightFilterSource.Intrinsic
				|| source == EFlyweightFilterSource.Effective)
			{
				foreach (var componentType in normalized)
				{
					if (!registry.TryGetComponentId(componentType, out _))
						throw new ArgumentException(
							$"Component type '{componentType}' is not registered in the intrinsic " +
							"registry; intrinsic and effective filters require registered component types.",
							nameof(types));
				}
			}

			// Local-source presence filters and local-source predicates read
			// untracked local storage: their named types are the cheap
			// presence facts the grouped path revalidates per candidate at
			// enumeration, so an ordinary local component added or removed
			// without a flyweight-surface operation still changes the match
			// set exactly as the per-entity path observes it. Optional outputs
			// never restrict the match set and are not revalidation facts.
			if (source == EFlyweightFilterSource.Local && cardinality != EFlyweightFilterCardinality.OptionalOutput)
			{
				foreach (var componentType in normalized)
				{
					if (!localRevalidationTypes.Contains(componentType))
						localRevalidationTypes.Add(componentType);
				}
			}

			filters.Add(new FlyweightTemplateFilter(source, cardinality, normalized.ToArray(), predicate));
		}
	}
}