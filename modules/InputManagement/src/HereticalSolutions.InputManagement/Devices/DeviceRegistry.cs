using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Owns all live devices across all backends: registration on backend
	/// connect events, handle assignment, direct-index lookup, and the
	/// per-frame source-state swap. No LINQ, no steady-state allocation.
	/// </summary>
	public sealed class DeviceRegistry
	{
		private readonly List<IInputDevice> devices;

		private readonly Dictionary<string, IInputDevice> devicesByStringId;

		private int nextHandle;

		public DeviceRegistry()
		{
			devices = new List<IInputDevice>(16);

			devicesByStringId = new Dictionary<string, IInputDevice>(16);

			nextHandle = 0;
		}

		/// <summary>All live devices (handle order).</summary>
		public IReadOnlyList<IInputDevice> Devices => devices;

		/// <summary>Number of live devices.</summary>
		public int Count => devices.Count;

		/// <summary>Device by index (0..<see cref="Count"/>).</summary>
		public IInputDevice this[int index] => devices[index];

		/// <summary>
		/// Registers a device and assigns its runtime handle. Called from
		/// backend connect notifications. Returns the assigned handle.
		/// </summary>
		public int Register(IInputDevice device)
		{
			if (device == null)
			{
				throw new ArgumentNullException(nameof(device));
			}

			if (devicesByStringId.ContainsKey(device.DeviceId))
			{
				return device.Handle;
			}

			int handle = nextHandle++;

			if (device is InputDeviceState state)
			{
				state.Handle = handle;
			}

			devices.Add(device);

			devicesByStringId[device.DeviceId] = device;

			return handle;
		}

		/// <summary>
		/// Unregisters a device. Returns false when it was not registered.
		/// </summary>
		public bool Unregister(IInputDevice device)
		{
			if (device == null)
			{
				return false;
			}

			if (!devicesByStringId.Remove(device.DeviceId))
			{
				return false;
			}

			devices.Remove(device);

			return true;
		}

		/// <summary>Finds a device by its string id, or null.</summary>
		public IInputDevice FindById(string deviceId)
		{
			if (deviceId == null)
			{
				return null;
			}

			devicesByStringId.TryGetValue(
				deviceId,
				out var device);

			return device;
		}

		/// <summary>
		/// Swaps current/previous source values on every device. Called by
		/// the manager once per frame before draining backend events.
		/// </summary>
		public void SwapAllSourceStates()
		{
			for (int i = 0; i < devices.Count; i++)
			{
				if (devices[i] is InputDeviceState state)
				{
					state.SwapSourceStates();
				}
			}
		}

		/// <summary>Removes all devices.</summary>
		public void Clear()
		{
			devices.Clear();

			devicesByStringId.Clear();
		}
	}
}
