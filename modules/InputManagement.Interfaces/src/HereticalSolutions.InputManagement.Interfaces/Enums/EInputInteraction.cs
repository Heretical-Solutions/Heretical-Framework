namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// How a bound input must be triggered for its requirement to report active.
	/// </summary>
	/// <remarks>
	/// Interactions split into two activity classes (see the composition rule
	/// in Docs/Input management/01_Architecture.md §7.1):
	/// edge interactions (<see cref="Press"/>, <see cref="Release"/>,
	/// <see cref="Tap"/>, <see cref="DoubleTap"/>, completed
	/// <see cref="Chord"/>/<see cref="Sequence"/>) report active only on the
	/// tick they fire; state interactions (<see cref="Continuous"/>,
	/// <see cref="Hold"/> in progress) report active every tick their
	/// condition holds.
	/// </remarks>
	public enum EInputInteraction : byte
	{
		/// <summary>Fires on the rising edge (actuation begins).</summary>
		Press = 0,

		/// <summary>Fires on the falling edge (actuation ends).</summary>
		Release,

		/// <summary>Fires once when actuation is held for at least the configured duration.</summary>
		Hold,

		/// <summary>Fires when a press is released within the tap window.</summary>
		Tap,

		/// <summary>Fires on the second tap within the double-tap window.</summary>
		DoubleTap,

		/// <summary>Active every tick while the source is actuated; carries the source value.</summary>
		Continuous,

		/// <summary>All member sources actuated within a simultaneous window.</summary>
		Chord,

		/// <summary>Ordered member presses completed within a timeout.</summary>
		Sequence,
	}
}
