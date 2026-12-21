using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A UI-agnostic "press anything to bind" operation: listens for the next
	/// actuation matching the filter, then completes with the winning source
	/// path. Obtain from the manager; poll or subscribe; dispose to cancel.
	/// </summary>
	public interface IRebindingOperation
		: IDisposable
	{
		/// <summary>True while listening.</summary>
		bool IsActive { get; }

		/// <summary>True when a source was captured. <see cref="CapturedSourcePath"/> is then valid.</summary>
		bool HasResult { get; }

		/// <summary>
		/// The captured source path in the DTO grammar
		/// (<c>"gamepad:ButtonSouth"</c>, <c>"KeyW"</c>…). Null until
		/// <see cref="HasResult"/> is true.
		/// </summary>
		string CapturedSourcePath { get; }

		/// <summary>Fired when the operation completes with a captured source.</summary>
		event Action<IRebindingOperation> Completed;

		/// <summary>Fired when the operation times out or is canceled.</summary>
		event Action<IRebindingOperation> Canceled;

		/// <summary>Cancels the operation.</summary>
		void Cancel();
	}
}
