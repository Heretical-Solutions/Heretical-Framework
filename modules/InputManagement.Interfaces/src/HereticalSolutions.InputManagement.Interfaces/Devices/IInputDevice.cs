namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// A physical input device exposed by a backend. Sources are enumerated
	/// dynamically — whatever the hardware reports (face buttons, triggers,
	/// sticks, trackpads, DualShock touchpad, back paddles, gyro…) — and any
	/// enumerated source is bindable by path. Optional output capabilities
	/// are discovered via pattern matching: <c>device is IHapticDevice</c>,
	/// <c>device is ILEDDevice</c>, <c>device is IAdaptiveTriggerDevice</c>.
	/// </summary>
	public interface IInputDevice
	{
		/// <summary>Runtime handle, unique within the manager session.</summary>
		int Handle { get; }

		/// <summary>
		/// Stable string identifier assigned by the backend
		/// (e.g. "unity-keyboard", "sdl-pad-3"). Edge use: DTOs, UI, logs.
		/// </summary>
		string DeviceId { get; }

		/// <summary>Human-readable name (e.g. "DualSense Wireless Controller").</summary>
		string DisplayName { get; }

		/// <summary>Broad device classification used by class-scoped source paths.</summary>
		EDeviceClass Class { get; }

		/// <summary>Current connection state.</summary>
		EInputDeviceConnectionState ConnectionState { get; }

		/// <summary>What this device can do.</summary>
		DeviceCapabilities Capabilities { get; }

		/// <summary>Manufacturer, transport, battery, etc.</summary>
		DeviceMetadata Metadata { get; }

		/// <summary>True when connected and functional.</summary>
		bool IsConnected { get; }

		/// <summary>Number of enumerated sources on this device.</summary>
		int SourceCount { get; }

		/// <summary>
		/// Reads the current value of a source. No boxing.
		/// </summary>
		/// <param name="sourceHandle">Backend-local source handle from <see cref="GetSourceHandle"/>.</param>
		InputValue ReadSource(int sourceHandle);

		/// <summary>
		/// Interns a source id to a backend-local handle, or returns the
		/// existing handle. Returns -1 if the device has no such source.
		/// </summary>
		int GetSourceHandle(string sourceId);

		/// <summary>
		/// Resolves a handle back to its source id (UI/debug use).
		/// Returns null for an invalid handle.
		/// </summary>
		string GetSourceId(int sourceHandle);

		/// <summary>
		/// The value kind a source natively produces, or
		/// <see cref="EInputValueKind.None"/> for an invalid handle.
		/// </summary>
		EInputValueKind GetSourceKind(int sourceHandle);

		/// <summary>Enumerates all source ids on this device (UI/debug use).</summary>
		void GetSourceIds(System.Collections.Generic.List<string> results);
	}
}
