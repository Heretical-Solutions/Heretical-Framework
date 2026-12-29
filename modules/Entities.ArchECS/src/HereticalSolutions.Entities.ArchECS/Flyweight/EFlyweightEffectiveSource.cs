namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// The effective source of one intrinsic-capable component of a bound
	/// entity, exposed as part of diagnostic/read results. <see cref="None"/>:
	/// no effective value (the record does not supply the component and no
	/// local value exists). <see cref="Intrinsic"/>: the shared intrinsic value
	/// of the pinned record. <see cref="Deviation"/>: a complete local override
	/// of a component the record supplies. <see cref="LocalOnly"/>: a local
	/// value for a component the record does not supply. <see cref="Suppressed"/>:
	/// explicitly suppressed — the effective component is absent without
	/// deleting the shared record.
	/// <para>
	/// Presence is tracked separately from the value: an explicit local
	/// <c>default(T)</c> or null value is a present deviation, never an encoding
	/// of absence or inheritance.
	/// </para>
	/// </summary>
	public enum EFlyweightEffectiveSource
	{
		/// <summary>No effective value.</summary>
		None = 0,

		/// <summary>The shared intrinsic value of the pinned record.</summary>
		Intrinsic = 1,

		/// <summary>A local override of a component the record supplies.</summary>
		Deviation = 2,

		/// <summary>A local value for a component the record does not supply.</summary>
		LocalOnly = 3,

		/// <summary>Explicitly suppressed; the effective component is absent.</summary>
		Suppressed = 4
	}
}