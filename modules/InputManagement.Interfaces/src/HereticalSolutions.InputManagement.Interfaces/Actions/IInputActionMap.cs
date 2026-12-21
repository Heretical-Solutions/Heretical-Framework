using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The consumer-facing read API of the input manager: action lookup,
	/// polling-style state reads, and action event subscription. Game code
	/// and UI depend on this surface only.
	/// </summary>
	public interface IInputActionMap
	{
		/// <summary>All currently live devices across all backends.</summary>
		IReadOnlyList<IInputDevice> Devices { get; }

		/// <summary>Interns an action id to a handle, or returns the existing handle. -1 when unknown.</summary>
		int GetActionHandle(string actionId);

		/// <summary>Resolves an action handle back to its id (UI/debug). Null when invalid.</summary>
		string GetActionId(int actionHandle);

		/// <summary>Polling read of an action's current state. False when the handle is unknown.</summary>
		bool TryGetState(
			int actionHandle,
			out ActionState state);

		/// <summary>Convenience: true while the action is active.</summary>
		bool IsActionActive(int actionHandle);

		/// <summary>Convenience: the action's current value, or <see cref="InputValue.None"/>.</summary>
		InputValue GetActionValue(int actionHandle);

		/// <summary>Subscribes to all action events. Unsubscribe via the returned disposable.</summary>
		IDisposable Subscribe(
			Action<ActionEvent> handler);

		/// <summary>Subscribes to one action's events. Unsubscribe via the returned disposable.</summary>
		IDisposable Subscribe(
			int actionHandle,
			Action<ActionEvent> handler);

		/// <summary>
		/// Starts a "press anything to bind" listen operation.
		/// </summary>
		/// <param name="classFilter">Only actuations from these device classes count.</param>
		/// <param name="timeoutSeconds">Auto-cancel after this long; 0 or negative = no timeout.</param>
		IRebindingOperation StartRebinding(
			EDeviceClass classFilter,
			float timeoutSeconds);
	}
}
