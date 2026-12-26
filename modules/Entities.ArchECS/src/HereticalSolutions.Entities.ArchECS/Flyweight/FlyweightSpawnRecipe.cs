using System;

using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The spawn recipe of one entity: the intrinsic record its binding pins,
	/// its local component defaults and initial deviations (component type to
	/// value pairs applied on reset), and its initially suppressed component
	/// types. <see cref="FlyweightEntityAccess.ResetToPrototype"/> reapplies
	/// the registered recipe; it is not the same as reverting deviations to the
	/// currently pinned record.
	/// <para>
	/// Values are stored as supplied: value-type components are captured as
	/// boxed copies, while reference-type components keep the caller's
	/// instance — the caller must supply values it intends the recipe to hold
	/// independently. Suppressed types must be intrinsic-capable components
	/// supplied by the recipe's record.
	/// </para>
	/// </summary>
	public readonly struct FlyweightSpawnRecipe
	{
		/// <summary>The intrinsic record the recipe's binding pins.</summary>
		public readonly IntrinsicRef Record;

		/// <summary>
		/// Local component defaults and initial deviations, applied on reset;
		/// component types must not repeat.
		/// </summary>
		public readonly IReadOnlyList<KeyValuePair<Type, object>> Components;

		/// <summary>
		/// Component types suppressed when the recipe is applied; every type
		/// must be intrinsic-capable and supplied by <see cref="Record"/>.
		/// </summary>
		public readonly IReadOnlyList<Type> InitiallySuppressed;

		public FlyweightSpawnRecipe(
			IntrinsicRef record,
			IReadOnlyList<KeyValuePair<Type, object>> components,
			IReadOnlyList<Type> initiallySuppressed)
		{
			Record = record;
			Components = components;
			InitiallySuppressed = initiallySuppressed;
		}
	}
}