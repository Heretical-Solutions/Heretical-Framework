using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// The input manager: backend lifecycle, device registry, per-frame
	/// event drain into typed source stores, the normalized clock, action
	/// evaluation, contexts, profiles and rebinding — composed as
	/// partial-class extensions of this type.
	/// </summary>
	public sealed partial class InputManager
		: IInputActionMap,
		  IDisposable
	{
		private readonly List<IInputBackend> backends;

		private readonly DeviceRegistry deviceRegistry;

		private readonly InputEventBuffer eventBuffer;

		// Dedicated input-polling thread (opt-in). Backends that support
		// threaded polling are pumped here instead of on the main thread.

		private InputThreadRunner inputThread;

		private bool threadingEnabled;

		/// <summary>
		/// Normalized manager clock in seconds. Backends timestamp events on
		/// their own clocks; per-backend offsets captured at registration
		/// normalize them onto this clock (architecture §12.1).
		/// </summary>
		private double currentTime;

		private long currentFrame;

		private bool disposed;

		public InputManager()
		{
			backends = new List<IInputBackend>(4);

			deviceRegistry = new DeviceRegistry();

			eventBuffer = new InputEventBuffer();

			currentTime = 0.0;

			currentFrame = 0;

			disposed = false;
		}

		/// <summary>All live devices across all backends.</summary>
		public IReadOnlyList<IInputDevice> Devices => deviceRegistry.Devices;

		/// <summary>The device registry (setup/debug).</summary>
		public DeviceRegistry DeviceRegistry => deviceRegistry;

		/// <summary>Normalized manager clock, seconds.</summary>
		public double CurrentTime => currentTime;

		/// <summary>Manager frame counter.</summary>
		public long CurrentFrame => currentFrame;

		/// <summary>True while the dedicated input thread is running.</summary>
		public bool IsInputThreadRunning =>
			inputThread != null
			&& inputThread.IsRunning;

		/// <summary>
		/// Enables or disables the dedicated input-polling thread. When
		/// enabled, backends reporting
		/// <see cref="IInputBackend.SupportsThreadedPolling"/> are pumped on
		/// the input thread; the rest keep polling on the main thread during
		/// <see cref="Update"/>. Safe to call at runtime.
		/// </summary>
		public void SetInputThreading(
			bool enabled,
			int pollRateHz = 250)
		{
			if (enabled == threadingEnabled)
			{
				return;
			}

			threadingEnabled = enabled;

			if (enabled)
			{
				inputThread = new InputThreadRunner(pollRateHz);

				for (int i = 0; i < backends.Count; i++)
				{
					inputThread.RegisterBackend(backends[i]);
				}

				inputThread.Start();
			}
			else
			{
				inputThread?.Dispose();

				inputThread = null;
			}
		}

		#region Backend lifecycle

		/// <summary>
		/// Registers a backend, hooks its device events, and adopts its
		/// already-connected devices. The backend must be initialized by the
		/// caller beforehand.
		/// </summary>
		public void RegisterBackend(IInputBackend backend)
		{
			if (backend == null)
			{
				throw new ArgumentNullException(nameof(backend));
			}

			if (backends.Contains(backend))
			{
				return;
			}

			backends.Add(backend);

			// If threading is on, register thread-capable backends with it.

			inputThread?.RegisterBackend(backend);

			backend.DeviceConnected += OnBackendDeviceConnected;

			backend.DeviceDisconnected += OnBackendDeviceDisconnected;

			for (int i = 0; i < backend.Devices.Count; i++)
			{
				deviceRegistry.Register(backend.Devices[i]);
			}
		}

		/// <summary>
		/// Unregisters a backend and removes its devices.
		/// </summary>
		public void UnregisterBackend(IInputBackend backend)
		{
			if (backend == null)
			{
				return;
			}

			if (!backends.Remove(backend))
			{
				return;
			}

			inputThread?.UnregisterBackend(backend);

			backend.DeviceConnected -= OnBackendDeviceConnected;

			backend.DeviceDisconnected -= OnBackendDeviceDisconnected;

			for (int i = 0; i < backend.Devices.Count; i++)
			{
				deviceRegistry.Unregister(backend.Devices[i]);
			}
		}

		private void OnBackendDeviceConnected(IInputDevice device)
		{
			deviceRegistry.Register(device);

			OnDeviceConnected(device);
		}

		private void OnBackendDeviceDisconnected(IInputDevice device)
		{
			deviceRegistry.Unregister(device);

			OnDeviceDisconnected(device);
		}

		/// <summary>
		/// Device became available. The action layer re-resolves
		/// class-scoped bindings (hot-plug).
		/// </summary>
		partial void OnDeviceConnected(IInputDevice device);

		/// <summary>
		/// Device became unavailable. The action layer zeroes its
		/// contribution and resets in-flight interaction state.
		/// </summary>
		partial void OnDeviceDisconnected(IInputDevice device);

		/// <summary>
		/// Context update, action evaluation, event dispatch. Implemented
		/// by the action-layer partial.
		/// </summary>
		partial void EvaluateActions(float deltaTime);

		#endregion

		#region Update loop

		/// <summary>
		/// Advances the manager one frame: swaps source states, polls all
		/// backends, drains their events into the typed source stores, then
		/// evaluates actions.
		/// </summary>
		public void Update(float deltaTime)
		{
			if (disposed)
			{
				return;
			}

			currentTime += deltaTime;

			currentFrame++;

			// 1. Previous-frame snapshot for edge detection.

			deviceRegistry.SwapAllSourceStates();

			// 2+3. Poll and drain every backend. Thread-capable backends are
			// polled on the input thread when threading is enabled; here we
			// only drain their (thread-safe) queues. The rest poll on the
			// main thread as before.

			for (int i = 0; i < backends.Count; i++)
			{
				var backend = backends[i];

				bool polledOnThread =
					threadingEnabled
					&& backend.SupportsThreadedPolling;

				if (!polledOnThread)
				{
					backend.PollEvents();
				}

				// Backends polled on a thread defer device connect/disconnect;
				// apply those on the main thread before draining events.

				if (backend is IDeferredDeviceChanges deferred)
				{
					deferred.ApplyPendingDeviceChanges();
				}

				DrainBackend(backend);
			}

			// Context update + action evaluation + dispatch.

			EvaluateActions(deltaTime);
		}

		private void DrainBackend(IInputBackend backend)
		{
			int count = backend.DrainEvents(eventBuffer.Span);

			if (count >= eventBuffer.Capacity)
			{
				// Overflow: grow so the next frame does not drop events.

				eventBuffer.EnsureCapacity(eventBuffer.Capacity * 2);
			}

			for (int i = 0; i < count; i++)
			{
				ref readonly var evt = ref eventBuffer[i];

				var device = FindDeviceByHandle(evt.DeviceHandle);

				if (device is InputDeviceState state)
				{
					state.WriteSource(
						evt.SourceHandle,
						evt.Value);
				}
			}
		}

		private IInputDevice FindDeviceByHandle(int handle)
		{
			// Handles are assigned in registration order; the devices list is
			// compacted on unregister, so handle != index after removals.
			// A linear scan over a handful of devices is allocation-free and
			// fast enough.

			var devices = deviceRegistry.Devices;

			for (int i = 0; i < devices.Count; i++)
			{
				if (devices[i].Handle == handle)
				{
					return devices[i];
				}
			}

			return null;
		}

		#endregion

		/// <inheritdoc/>
		public void Dispose()
		{
			if (disposed)
			{
				return;
			}

			disposed = true;

			// Stop the input thread before tearing down backends.

			inputThread?.Dispose();

			inputThread = null;

			for (int i = 0; i < backends.Count; i++)
			{
				backends[i].DeviceConnected -= OnBackendDeviceConnected;

				backends[i].DeviceDisconnected -= OnBackendDeviceDisconnected;
			}

			backends.Clear();

			deviceRegistry.Clear();
		}
	}
}
