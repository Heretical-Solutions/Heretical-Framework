using System;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Runtime record of one streaming cell: baked descriptor plus a legal-
	/// transition state machine (spec §3:
	/// Unloaded → Queued → Loading → Loaded → Activating → Resident, with
	/// Evicting on the way out and cancellation returning to Unloaded).
	/// </summary>
	public sealed class StreamingCell : IStreamingCell
	{
		private CellState state;

		private IStreamingHandle handle;

		public StreamingCell(in StreamingCellDescriptor descriptor)
		{
			Descriptor = descriptor;
			state = CellState.Unloaded;
			handle = null;
		}

		/// <inheritdoc/>
		public StreamingCellId Id => Descriptor.Id;

		/// <inheritdoc/>
		public StreamingCellDescriptor Descriptor { get; }

		/// <inheritdoc/>
		public CellState State => state;

		/// <inheritdoc/>
		public IStreamingHandle Handle => handle;

		/// <inheritdoc/>
		public bool IsPresented => state == CellState.Resident;

		/// <summary>
		/// Transitions to <paramref name="next"/>; the handle is attached on
		/// Queued/Loading and detached on Unloaded. Throws on an illegal
		/// transition.
		/// </summary>
		public void TransitionTo(CellState next, IStreamingHandle newHandle = null)
		{
			if (!IsLegal(state, next))
				throw new InvalidOperationException(
					$"[StreamingCell] Illegal transition {state} -> {next} for cell {Id}");

			state = next;

			if (newHandle != null)
				handle = newHandle;

			if (next == CellState.Unloaded)
				handle = null;
		}

		/// <summary>
		/// True when the transition from <paramref name="from"/> to
		/// <paramref name="to"/> is legal. Cancellation (to Unloaded) is
		/// legal from Queued/Loading; eviction returns through Evicting.
		/// </summary>
		public static bool IsLegal(CellState from, CellState to)
		{
			switch (from)
			{
				case CellState.Unloaded:
					return to == CellState.Queued;

				case CellState.Queued:
					return to == CellState.Loading
						|| to == CellState.Unloaded; // cancelled before start

				case CellState.Loading:
					return to == CellState.Loaded
						|| to == CellState.Unloaded; // cancelled in flight

				case CellState.Loaded:
					return to == CellState.Activating
						|| to == CellState.Unloaded; // released before activation

				case CellState.Activating:
					return to == CellState.Resident
						|| to == CellState.Evicting;

				case CellState.Resident:
					return to == CellState.Evicting;

				case CellState.Evicting:
					return to == CellState.Unloaded;

				default:
					return false;
			}
		}
	}
}
