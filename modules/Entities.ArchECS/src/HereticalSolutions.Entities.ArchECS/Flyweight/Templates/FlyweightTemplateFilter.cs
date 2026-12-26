using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The cardinality dimension of a system-template presence filter.
	/// <c>All</c> requires every named type; <c>Any</c> requires at least one
	/// named type, where an empty type set imposes no type restriction rather
	/// than matching nothing; <c>None</c> requires no named type to be present,
	/// where an empty type set is vacuously satisfied; and
	/// <c>OptionalOutput</c> never filters — it declares a
	/// value/source/absence output for the execution phase to read without
	/// restricting the match set. OptionalOutput is a separately named
	/// dimension, not another name for Any.
	/// </summary>
	internal enum EFlyweightFilterCardinality
	{
		/// <summary>Every named type must be present in the selected source.</summary>
		All,

		/// <summary>
		/// At least one named type must be present; an empty type set imposes
		/// no type restriction.
		/// </summary>
		Any,

		/// <summary>
		/// No named type may be present; an empty type set is vacuously
		/// satisfied.
		/// </summary>
		None,

		/// <summary>
		/// Never filters: declares an output (value, source, or absence) for
		/// the execution phase without restricting the match set.
		/// </summary>
		OptionalOutput
	}

	/// <summary>
	/// The runtime facts one candidate entity presents to filter evaluation:
	/// the backend world and native entity, the framework reference, the
	/// pinned binding, the intrinsic registry, the flyweight surface used for
	/// effective reads, and the per-entity effective inspection entries used
	/// by type-driven effective-presence filters.
	/// </summary>
	internal struct FlyweightFilterEvaluation
	{
		/// <summary>The backend world holding the candidate entity.</summary>
		public World World;

		/// <summary>The backend-native identity of the candidate entity.</summary>
		public Entity Native;

		/// <summary>The framework entity reference of the candidate entity.</summary>
		public EntityRef EntityRef;

		/// <summary>The candidate's pinned intrinsic binding.</summary>
		public FlyweightBinding Binding;

		/// <summary>The intrinsic registry the binding's records resolve in.</summary>
		public IIntrinsicRegistry Registry;

		/// <summary>
		/// The flyweight surface used for effective value reads; null when the
		/// template was composed without effective reads.
		/// </summary>
		public FlyweightEntityAccess Access;

		/// <summary>
		/// The candidate's inspected intrinsic-capable components keyed by
		/// component type, or null when the template declares no effective
		/// presence filter (effective presence filters populate it per
		/// candidate).
		/// </summary>
		public IReadOnlyDictionary<Type, FlyweightInspectionEntry> EffectiveEntries;
	}

	/// <summary>
	/// One declared filter of a system template: an explicit source (local,
	/// intrinsic, effective), a cardinality (All, Any, None, OptionalOutput),
	/// the named component types, and an optional typed value predicate over
	/// the selected source. A value predicate over an absent component does
	/// not match: presence is required before the predicate runs.
	/// </summary>
	internal sealed class FlyweightTemplateFilter
	{
		/// <summary>The source the filter names.</summary>
		public EFlyweightFilterSource Source { get; }

		/// <summary>The cardinality of the filter.</summary>
		public EFlyweightFilterCardinality Cardinality { get; }

		/// <summary>The named component types (never null; possibly empty).</summary>
		public Type[] Types { get; }

		/// <summary>The optional typed value predicate, or null.</summary>
		public FlyweightPredicateFilter Predicate { get; }

		public FlyweightTemplateFilter(
			EFlyweightFilterSource source,
			EFlyweightFilterCardinality cardinality,
			Type[] types,
			FlyweightPredicateFilter predicate)
		{
			Source = source;
			Cardinality = cardinality;
			Types = types;
			Predicate = predicate;
		}

		/// <summary>
		/// True when the filter restricts the match set (every cardinality
		/// except OptionalOutput).
		/// </summary>
		public bool FiltersMatchSet => Cardinality != EFlyweightFilterCardinality.OptionalOutput;

		/// <summary>
		/// Evaluates the presence part of the filter for one candidate.
		/// OptionalOutput never restricts. An empty Any type set imposes no
		/// type restriction; empty All/None are vacuously satisfied.
		/// </summary>
		public bool MatchesPresence(FlyweightFilterEvaluation evaluation)
		{
			if (!FiltersMatchSet)
				return true;

			switch (Cardinality)
			{
				case EFlyweightFilterCardinality.All:
					foreach (var componentType in Types)
					{
						if (!IsPresent(componentType, evaluation))
							return false;
					}

					return true;

				case EFlyweightFilterCardinality.Any:
					if (Types.Length == 0)
						return true;

					foreach (var componentType in Types)
					{
						if (IsPresent(componentType, evaluation))
							return true;
					}

					return false;

				case EFlyweightFilterCardinality.None:
					foreach (var componentType in Types)
					{
						if (IsPresent(componentType, evaluation))
							return false;
					}

					return true;

				default:
					return true;
			}
		}

		private bool IsPresent(Type componentType, FlyweightFilterEvaluation evaluation)
		{
			switch (Source)
			{
				case EFlyweightFilterSource.Local:
					return evaluation.World.Has(evaluation.Native, componentType);

				case EFlyweightFilterSource.Intrinsic:
					return RecordSupplies(evaluation.Registry, evaluation.Binding.Record, componentType);

				case EFlyweightFilterSource.Effective:
					return EffectivePresence(componentType, evaluation);

				default:
					return false;
			}
		}

		/// <summary>
		/// Effective presence for one type: the inspected effective source is
		/// a present source (intrinsic, deviation, or local-only). A type the
		/// inspection does not cover resolves to absence.
		/// </summary>
		private static bool EffectivePresence(Type componentType, FlyweightFilterEvaluation evaluation)
		{
			if (evaluation.EffectiveEntries == null)
				return false;

			if (!evaluation.EffectiveEntries.TryGetValue(componentType, out var entry))
				return false;

			return IsPresentSource(entry.Source);
		}

		internal static bool IsPresentSource(EFlyweightEffectiveSource source)
		{
			return source == EFlyweightEffectiveSource.Intrinsic
				|| source == EFlyweightEffectiveSource.Deviation
				|| source == EFlyweightEffectiveSource.LocalOnly;
		}

		/// <summary>
		/// True when the bound record supplies the component type: the type is
		/// registered in the registry and appears in the record's sorted
		/// component-schema-id set.
		/// </summary>
		internal static bool RecordSupplies(
			IIntrinsicRegistry registry,
			IntrinsicRef record,
			Type componentType)
		{
			if (!registry.TryGetComponentId(componentType, out var componentId))
				return false;

			if (!registry.TryGetRecordComponentIds(record, out var componentIds))
				return false;

			int low = 0;
			int high = componentIds.Count - 1;

			while (low <= high)
			{
				int mid = low + ((high - low) / 2);
				int comparison = componentIds[mid].CompareTo(componentId);

				if (comparison == 0)
					return true;

				if (comparison < 0)
					low = mid + 1;
				else
					high = mid - 1;
			}

			return false;
		}
	}
}