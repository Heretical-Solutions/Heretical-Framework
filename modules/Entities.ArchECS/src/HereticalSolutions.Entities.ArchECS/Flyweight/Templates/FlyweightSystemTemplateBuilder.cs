using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// Declares an effective-entity system template: the template that runs
	/// once for every entity that qualifies, including entities whose
	/// intrinsics qualify with no local components of their own. Filters name
	/// their source explicitly — <see cref="EFlyweightFilterSource.Local"/>,
	/// <see cref="EFlyweightFilterSource.Intrinsic"/>, or
	/// <see cref="EFlyweightFilterSource.Effective"/> — and their cardinality
	/// (All, Any, None, or the never-filtering OptionalOutput). The template
	/// executes through the existing entity-manager and flyweight surface; it
	/// is not a parallel system framework.
	/// <para>
	/// Candidate discovery is the correctness-first cold path: an ordinary
	/// bound-only backend query collects the candidates, the flyweight
	/// surface resolves effective presence and values, and every filter is
	/// evaluated per candidate. The binding requirement is Required in this
	/// initial surface: <see cref="RequireBinding"/> must be declared before
	/// <see cref="Build"/>, and unbound entities are never candidates. Bound
	/// and unbound union queries are a later explicit design.
	/// </para>
	/// <para>
	/// Composition contract: the registry must be the registry the access was
	/// composed with, and the access the entity manager's flyweight surface —
	/// one surface per registry/manager is the supported composition. Candidate
	/// discovery is a world-wide binding query, so two access instances sharing
	/// a manager and registry with different owning domains would both surface
	/// their entities. Template execution is a structural-stable operation: run
	/// it while the world's storage is stable (between phases or at a drain
	/// boundary), never during an in-flight enumeration.
	/// </para>
	/// </summary>
	public sealed class FlyweightSystemTemplateBuilder
	{
		private readonly ArchECSEntityManager manager;

		private readonly FlyweightEntityAccess access;

		private readonly IIntrinsicRegistry registry;

		private readonly List<FlyweightTemplateFilter> filters =
			new List<FlyweightTemplateFilter>();

		private bool bindingRequired;

		private bool orderByEntityId;

		/// <summary>
		/// Creates a builder over one entity manager, its flyweight surface,
		/// and the intrinsic registry the surface resolves records in. Null
		/// arguments are programmer errors and throw.
		/// </summary>
		public FlyweightSystemTemplateBuilder(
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
		public FlyweightSystemTemplateBuilder RequireBinding()
		{
			bindingRequired = true;
			return this;
		}

		/// <summary>
		/// Requests deterministic ordering: candidates are evaluated in
		/// ascending entity-reference identity order instead of backend
		/// enumeration order. Use it where the simulation requires a stable
		/// execution order independent of backend chunk layout.
		/// </summary>
		public FlyweightSystemTemplateBuilder OrderByEntityId()
		{
			orderByEntityId = true;
			return this;
		}

		/// <summary>
		/// Requires every named local component type to be present in local
		/// storage (a deviation or a local extra counts; the bound record is
		/// irrelevant). Any type is acceptable, registered or not.
		/// </summary>
		public FlyweightSystemTemplateBuilder LocalAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named local component type to be present; an
		/// empty type set imposes no type restriction.
		/// </summary>
		public FlyweightSystemTemplateBuilder LocalAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named local component type to be present; an empty type
		/// set is vacuously satisfied.
		/// </summary>
		public FlyweightSystemTemplateBuilder LocalNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.None, types, null);
			return this;
		}

		/// <summary>
		/// Requires every named type to be supplied by the bound shared
		/// record, ignoring local deviation and suppression. Every type must
		/// be registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder IntrinsicAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named type to be supplied by the bound shared
		/// record; an empty type set imposes no type restriction. Every type
		/// must be registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder IntrinsicAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named type to be supplied by the bound shared record;
		/// an empty type set is vacuously satisfied. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder IntrinsicNone(params Type[] types)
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
		public FlyweightSystemTemplateBuilder EffectiveAll(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.All, types, null);
			return this;
		}

		/// <summary>
		/// Requires at least one named type to have a present effective value;
		/// an empty type set imposes no type restriction. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder EffectiveAny(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.Any, types, null);
			return this;
		}

		/// <summary>
		/// Requires no named type to have a present effective value: explicit
		/// suppression counts as absence, and so does a type supplied from
		/// nowhere. Every type must be registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder EffectiveNone(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Effective, EFlyweightFilterCardinality.None, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named local types as optional outputs: the execution
		/// phase may read their value and absence, but the filter never
		/// restricts the match set. OptionalOutput is not another name for
		/// Any.
		/// </summary>
		public FlyweightSystemTemplateBuilder OptionalLocalOutput(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Local, EFlyweightFilterCardinality.OptionalOutput, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named record-supplied types as optional outputs: the
		/// execution phase may read the record's value and absence, but the
		/// filter never restricts the match set. Every type must be registered
		/// in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder OptionalIntrinsicOutput(params Type[] types)
		{
			AddFilter(EFlyweightFilterSource.Intrinsic, EFlyweightFilterCardinality.OptionalOutput, types, null);
			return this;
		}

		/// <summary>
		/// Declares the named types as optional effective outputs: the
		/// execution phase may read the effective value, source, and absence,
		/// but the filter never restricts the match set. Every type must be
		/// registered in the intrinsic registry.
		/// </summary>
		public FlyweightSystemTemplateBuilder OptionalEffectiveOutput(params Type[] types)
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
		public FlyweightSystemTemplateBuilder Where<T>(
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

			filters.Add(new FlyweightTemplateFilter(
				source,
				EFlyweightFilterCardinality.All,
				new[] { typeof(T) },
				new FlyweightTypedPredicateFilter<T>(source, predicate, componentId)));

			return this;
		}

		/// <summary>
		/// Builds the template. Throws when the binding requirement was not
		/// declared: this initial surface discovers bound candidates only.
		/// </summary>
		/// <exception cref="InvalidOperationException">
		/// <see cref="RequireBinding"/> was not declared.
		/// </exception>
		public FlyweightEffectiveEntityTemplate Build()
		{
			if (!bindingRequired)
				throw new InvalidOperationException(
					"The binding requirement must be declared with RequireBinding before the " +
					"template is built: this surface discovers bound candidates only, and " +
					"bound/unbound union queries are a later explicit design.");

			return new FlyweightEffectiveEntityTemplate(
				manager,
				access,
				registry,
				filters.ToArray(),
				orderByEntityId);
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

			filters.Add(new FlyweightTemplateFilter(source, cardinality, normalized.ToArray(), predicate));
		}
	}
}