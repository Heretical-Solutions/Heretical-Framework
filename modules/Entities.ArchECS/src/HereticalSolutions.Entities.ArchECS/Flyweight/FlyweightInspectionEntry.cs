using System;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// One inspected intrinsic-capable component of an entity: its effective
	/// source, whether a local value exists, whether it is suppressed, and
	/// whether the entity carries the inconsistent native state (suppression
	/// together with a local value).
	/// </summary>
	public readonly struct FlyweightInspectionEntry
	{
		/// <summary>The intrinsic-capable component type.</summary>
		public readonly Type ComponentType;

		/// <summary>The effective source of the component.</summary>
		public readonly EFlyweightEffectiveSource Source;

		/// <summary>Whether the entity carries a local value of the type.</summary>
		public readonly bool HasLocalValue;

		/// <summary>Whether the component is suppressed on the binding.</summary>
		public readonly bool IsSuppressed;

		/// <summary>
		/// Whether a suppression and a local value coexist; suppression wins
		/// for the effective result.
		/// </summary>
		public readonly bool IsInconsistentNativeState;

		public FlyweightInspectionEntry(
			Type componentType,
			EFlyweightEffectiveSource source,
			bool hasLocalValue,
			bool isSuppressed,
			bool isInconsistentNativeState)
		{
			ComponentType = componentType;
			Source = source;
			HasLocalValue = hasLocalValue;
			IsSuppressed = isSuppressed;
			IsInconsistentNativeState = isInconsistentNativeState;
		}
	}
}