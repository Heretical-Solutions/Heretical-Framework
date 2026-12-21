using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// A scripted backend for tests: no Unity, no SDL. Tests register
	/// devices/sources, enqueue timestamped source events, and drive the
	/// manager frame by frame. Also serves as the reference implementation
	/// of <see cref="IInputBackend"/> semantics for real backends.
	/// </summary>
	public sealed class FakeInputBackend
		: IInputBackend
	{
		private readonly List<IInputDevice> devices;

		private readonly List<InputSourceEvent> pendingEvents;

		private double clock;

		private long frame;

		public FakeInputBackend(
			EDeviceClass classFilter = EDeviceClass.All)
		{
			DeviceClassFilter = classFilter;

			devices = new List<IInputDevice>();

			pendingEvents = new List<InputSourceEvent>(64);

			clock = 0.0;

			frame = 0;
		}

		/// <inheritdoc/>
		public bool IsInitialized { get; private set; }

		/// <inheritdoc/>
		public bool SupportsThreadedPolling { get; set; }

		/// <inheritdoc/>
		public EDeviceClass DeviceClassFilter { get; }

		/// <inheritdoc/>
		public IReadOnlyList<IInputDevice> Devices => devices;

		/// <inheritdoc/>
		public event Action<IInputDevice> DeviceConnected;

		/// <inheritdoc/>
		public event Action<IInputDevice> DeviceDisconnected;

		/// <inheritdoc/>
		public bool Initialize()
		{
			IsInitialized = true;

			return true;
		}

		/// <inheritdoc/>
		public void Shutdown()
		{
			IsInitialized = false;
		}

		/// <summary>Advances the fake clock/frame. Call once per manager Update.</summary>
		public void AdvanceFrame(double deltaTime)
		{
			clock += deltaTime;

			frame++;
		}

		/// <summary>The fake backend clock (seconds).</summary>
		public double Clock => clock;

		/// <summary>
		/// Creates and connects a fake device with the given sources.
		/// </summary>
		public FakeInputDevice AddDevice(
			string deviceId,
			string displayName,
			EDeviceClass deviceClass,
			params (string sourceId, EInputValueKind kind)[] sources)
		{
			var device = new FakeInputDevice(
				deviceId,
				displayName,
				deviceClass);

			foreach (var (sourceId, kind) in sources)
			{
				device.RegisterSource(sourceId, kind);
			}

			device.SetConnectionState(EInputDeviceConnectionState.Connected);

			devices.Add(device);

			DeviceConnected?.Invoke(device);

			return device;
		}

		/// <summary>Disconnects and removes a device.</summary>
		public void RemoveDevice(FakeInputDevice device)
		{
			if (device == null)
			{
				return;
			}

			device.SetConnectionState(EInputDeviceConnectionState.Disconnected);

			if (devices.Remove(device))
			{
				DeviceDisconnected?.Invoke(device);
			}
		}

		/// <summary>
		/// Enqueues a source value change, timestamped on the fake clock.
		/// </summary>
		public void PushEvent(
			FakeInputDevice device,
			string sourceId,
			InputValue value)
		{
			int sourceHandle = device.GetSourceHandle(sourceId);

			if (sourceHandle < 0)
			{
				throw new ArgumentException(
					$"FakeInputBackend: device '{device.DeviceId}' has no source '{sourceId}'.");
			}

			pendingEvents.Add(new InputSourceEvent(
				device.Handle,
				sourceHandle,
				value,
				clock,
				frame));
		}

		/// <inheritdoc/>
		public void PollEvents()
		{
			// Events are enqueued imperatively by tests; nothing to poll.
		}

		/// <inheritdoc/>
		public int DrainEvents(Span<InputSourceEvent> buffer)
		{
			int count = Math.Min(
				pendingEvents.Count,
				buffer.Length);

			for (int i = 0; i < count; i++)
			{
				buffer[i] = pendingEvents[i];
			}

			pendingEvents.RemoveRange(0, count);

			return count;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			Shutdown();

			devices.Clear();

			pendingEvents.Clear();
		}
	}
}
