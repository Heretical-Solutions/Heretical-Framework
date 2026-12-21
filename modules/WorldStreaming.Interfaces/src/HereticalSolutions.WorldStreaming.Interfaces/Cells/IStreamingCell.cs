namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Runtime cell record: the state machine of one cell, its baked
	/// descriptor, and the handle currently held (if any). Queries about
	/// non-resident cells say "not resident" — never invent state.
	/// </summary>
	public interface IStreamingCell
	{
		/// <summary>Cell identity.</summary>
		StreamingCellId Id { get; }

		/// <summary>Baked world description of the cell.</summary>
		StreamingCellDescriptor Descriptor { get; }

		/// <summary>Current state of the cell's state machine.</summary>
		CellState State { get; }

		/// <summary>
		/// The load handle currently held, or null. Held in states
		/// <see cref="CellState.Queued"/>..<see cref="CellState.Evicting"/>.
		/// </summary>
		IStreamingHandle Handle { get; }

		/// <summary>True when the cell's instances are present (state == Resident).</summary>
		bool IsPresented { get; }
	}
}
