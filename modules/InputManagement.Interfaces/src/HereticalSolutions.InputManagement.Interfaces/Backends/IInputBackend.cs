using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// An input source plugin (Unity legacy input, SDL, scripted test fake).
	/// Multiple backends run simultaneously under one manager; each declares
	/// via <see cref="DeviceClassFilter"/> which device classes it feeds in
	/// the current environment, so e.g. Unity captures keyboard/mouse while
	/// SDL captures gamepads without double-feeding.
	/// </summary>
	public interface IInputBackend
		: IDisposable
	{
		/// <summary>True after a successful <see cref="Initialize"/>.</summary>
		bool IsInitialized { get; }

		/// <summary>
		/// The device classes this backend will feed. Configuration, not
		/// capability — the SDL backend can capture keyboard/mouse, but a
		/// Unity host typically restricts it to gamepads/sensors.
		/// </summary>
		EDeviceClass DeviceClassFilter { get; }

		/// <summary>Devices currently exposed by this backend.</summary>
		IReadOnlyList<IInputDevice> Devices { get; }

		/// <summary>
		/// Whether <see cref="PollEvents"/> is safe to call from a dedicated
		/// input thread. Backends wrapping main-thread-only APIs (Unity legacy
		/// <c>Input</c>) must return false; backends over thread-safe native
		/// stacks (SDL) may return true. When true, the backend's internal
		/// event buffer must be thread-safe against a concurrent
		/// <see cref="DrainEvents"/> on the main thread.
		/// </summary>
		bool SupportsThreadedPolling { get; }

		/// <summary>Initializes the backend. Idempotent.</summary>
		/// <returns>False when the backend cannot operate (missing native lib, etc.).</returns>
		bool Initialize();

		/// <summary>Shuts the backend down and disconnects its devices.</summary>
		void Shutdown();

		/// <summary>
		/// Polls the underlying stack and buffers this frame's source events
		/// for the core to drain via <see cref="DrainEvents"/>.
		/// </summary>
		void PollEvents();

		/// <summary>
		/// Copies buffered events into <paramref name="buffer"/> and clears
		/// the backend's buffer. Returns the number of events written (capped
		/// at buffer length; excess events are dropped and should be logged).
		/// </summary>
		int DrainEvents(Span<InputSourceEvent> buffer);

		/// <summary>Fired when a device becomes available.</summary>
		event Action<IInputDevice> DeviceConnected;

		/// <summary>Fired when a device becomes unavailable.</summary>
		event Action<IInputDevice> DeviceDisconnected;
	}
}
