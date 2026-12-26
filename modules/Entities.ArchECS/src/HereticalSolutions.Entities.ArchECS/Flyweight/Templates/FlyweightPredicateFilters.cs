using System;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// One typed value predicate of a system template over an explicitly
	/// named source. Internal: predicates are declared through the builder's
	/// generic declaration surface, never constructed directly.
	/// </summary>
	internal abstract class FlyweightPredicateFilter
	{
		/// <summary>
		/// True when the selected source holds a present value for the
		/// predicate's component type and the predicate accepts that value. A
		/// value predicate over an absent component does not match.
		/// </summary>
		public abstract bool Matches(FlyweightFilterEvaluation evaluation);
	}

	/// <summary>
	/// The typed value predicate captured at declaration time: the component
	/// type, the selected source, and the caller's predicate over the typed
	/// value. Local reads go through the backend's typed storage; intrinsic
	/// reads go through the registry's unboxed typed record read; effective
	/// reads go through the flyweight surface's effective resolution. All
	/// three require presence before the predicate runs.
	/// </summary>
	/// <typeparamref name="T">The predicate's component type.</typeparamref>
	internal sealed class FlyweightTypedPredicateFilter<T> : FlyweightPredicateFilter
	{
		private readonly EFlyweightFilterSource source;

		private readonly Func<T, bool> predicate;

		private readonly uint componentId;

		public FlyweightTypedPredicateFilter(
			EFlyweightFilterSource source,
			Func<T, bool> predicate,
			uint componentId)
		{
			this.source = source;
			this.predicate = predicate;
			this.componentId = componentId;
		}

		public override bool Matches(FlyweightFilterEvaluation evaluation)
		{
			switch (source)
			{
				case EFlyweightFilterSource.Local:
					if (!evaluation.World.Has<T>(evaluation.Native))
						return false;

					return predicate(evaluation.World.Get<T>(evaluation.Native));

				case EFlyweightFilterSource.Intrinsic:
					if (!FlyweightTemplateFilter.RecordSupplies(
							evaluation.Registry,
							evaluation.Binding.Record,
							typeof(T)))
						return false;

					T intrinsicValue;

					if (!evaluation.Registry.TryGetComponent(
							evaluation.Binding.Record,
							componentId,
							out intrinsicValue))
						return false;

					return predicate(intrinsicValue);

				case EFlyweightFilterSource.Effective:
					if (evaluation.Access == null)
						return false;

					FlyweightEffectiveResult<T> result;

					if (!evaluation.Access.TryResolveEffective<T>(evaluation.EntityRef, out result))
						return false;

					return FlyweightTemplateFilter.IsPresentSource(result.Source)
						&& predicate(result.Value);

				default:
					return false;
			}
		}
	}
}