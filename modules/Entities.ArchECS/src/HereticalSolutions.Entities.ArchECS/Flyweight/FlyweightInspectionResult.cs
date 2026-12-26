using System.Collections.Generic;

using HereticalSolutions.Entities.Flyweight;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The inspected flyweight state of one entity: its binding state, pinned
	/// record reference, binding version, resolved record revision, and one
	/// entry per inspected intrinsic-capable component. Byte-level memory and
	/// network cost reporting is not part of this inspection; the entry set
	/// covers effective source, deviations, suppression, and record revision.
	/// </summary>
	public readonly struct FlyweightInspectionResult
	{
		/// <summary>The entity's binding state.</summary>
		public readonly EFlyweightBindingState BindingState;

		/// <summary>The pinned record reference (default when unbound).</summary>
		public readonly IntrinsicRef Record;

		/// <summary>The binding version (0 when unbound).</summary>
		public readonly uint BindingVersion;

		/// <summary>The resolved record revision (0 when unbound or invalid).</summary>
		public readonly uint RecordRevision;

		/// <summary>One entry per inspected intrinsic-capable component.</summary>
		public readonly IReadOnlyList<FlyweightInspectionEntry> Entries;

		public FlyweightInspectionResult(
			EFlyweightBindingState bindingState,
			IntrinsicRef record,
			uint bindingVersion,
			uint recordRevision,
			IReadOnlyList<FlyweightInspectionEntry> entries)
		{
			BindingState = bindingState;
			Record = record;
			BindingVersion = bindingVersion;
			RecordRevision = recordRevision;
			Entries = entries;
		}
	}
}