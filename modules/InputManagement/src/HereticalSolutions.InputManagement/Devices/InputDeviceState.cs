using System.Collections.Generic;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Base implementation of <see cref="IInputDevice"/> for backends:
	/// handle/class assignment, dynamic source registration with interning,
	/// and a direct-index current/previous value store. Backends write
	/// values via <see cref="WriteSource"/>; the core swaps prev/current
	/// once per frame via <see cref="SwapSourceStates"/>.
	/// </summary>
	public class InputDeviceState
		: IInputDevice
	{
		private readonly List<string> sourceIds;

		private readonly List<EInputValueKind> sourceKinds;

		private readonly Dictionary<string, int> sourceHandleById;

		private InputValue[] currentValues;

		private InputValue[] previousValues;

		public int Handle { get; set; }

		public string DeviceId { get; }

		public string DisplayName { get; }

		public EDeviceClass Class { get; }

		public EInputDeviceConnectionState ConnectionState { get; private set; }

		public DeviceCapabilities Capabilities { get; private set; }

		public DeviceMetadata Metadata { get; private set; }

		public bool IsConnected =>
			ConnectionState == EInputDeviceConnectionState.Connected;

		public int SourceCount => sourceIds.Count;

		public InputDeviceState(
			string deviceId,
			string displayName,
			EDeviceClass deviceClass)
		{
			DeviceId = deviceId;

			DisplayName = displayName;

			Class = deviceClass;

			ConnectionState = EInputDeviceConnectionState.Disconnected;

			Capabilities = default;

			Metadata = DeviceMetadata.CreateDefault(displayName);

			sourceIds = new List<string>();

			sourceKinds = new List<EInputValueKind>();

			sourceHandleById = new Dictionary<string, int>();

			currentValues = new InputValue[0];

			previousValues = new InputValue[0];
		}

		#region Configuration (backend-facing)

		/// <summary>Sets capabilities after detection.</summary>
		public void SetCapabilities(DeviceCapabilities capabilities)
		{
			Capabilities = capabilities;
		}

		/// <summary>Sets metadata after detection.</summary>
		public void SetMetadata(DeviceMetadata metadata)
		{
			Metadata = metadata;
		}

		/// <summary>Sets the connection state.</summary>
		public void SetConnectionState(EInputDeviceConnectionState state)
		{
			ConnectionState = state;
		}

		/// <summary>
		/// Registers a source and returns its handle. Idempotent per id.
		/// </summary>
		public int RegisterSource(
			string sourceId,
			EInputValueKind kind)
		{
			if (sourceHandleById.TryGetValue(
				sourceId,
				out int existing))
			{
				return existing;
			}

			int handle = sourceIds.Count;

			sourceIds.Add(sourceId);

			sourceKinds.Add(kind);

			sourceHandleById[sourceId] = handle;

			// Grow value stores (setup-phase allocation only).

			var newCurrent = new InputValue[handle + 1];

			var newPrevious = new InputValue[handle + 1];

			for (int i = 0; i < currentValues.Length; i++)
			{
				newCurrent[i] = currentValues[i];

				newPrevious[i] = previousValues[i];
			}

			currentValues = newCurrent;

			previousValues = newPrevious;

			return handle;
		}

		/// <summary>
		/// Writes a source value (backend-facing, during event drain).
		/// </summary>
		public void WriteSource(
			int sourceHandle,
			in InputValue value)
		{
			if ((uint)sourceHandle >= (uint)currentValues.Length)
			{
				return;
			}

			currentValues[sourceHandle] = value;
		}

		/// <summary>
		/// Copies current values to previous. Called by the manager exactly
		/// once per frame before draining new events, so edge detection is
		/// consistent across all interactions. This is a COPY, not a swap:
		/// current values persist (a held button stays held), and backends
		/// overwrite only sources that changed this frame.
		/// </summary>
		public void SwapSourceStates()
		{
			// previous = current (snapshot), current retained.

			for (int i = 0; i < currentValues.Length; i++)
			{
				previousValues[i] = currentValues[i];
			}
		}

		/// <summary>
		/// Reads the previous frame's value of a source.
		/// </summary>
		public InputValue ReadPreviousSource(int sourceHandle)
		{
			if ((uint)sourceHandle >= (uint)previousValues.Length)
			{
				return InputValue.None;
			}

			return previousValues[sourceHandle];
		}

		#endregion

		#region IInputDevice

		/// <inheritdoc/>
		public InputValue ReadSource(int sourceHandle)
		{
			if ((uint)sourceHandle >= (uint)currentValues.Length)
			{
				return InputValue.None;
			}

			return currentValues[sourceHandle];
		}

		/// <inheritdoc/>
		public int GetSourceHandle(string sourceId)
		{
			if (sourceId == null)
			{
				return -1;
			}

			if (sourceHandleById.TryGetValue(
				sourceId,
				out int handle))
			{
				return handle;
			}

			return -1;
		}

		/// <inheritdoc/>
		public string GetSourceId(int sourceHandle)
		{
			if ((uint)sourceHandle >= (uint)sourceIds.Count)
			{
				return null;
			}

			return sourceIds[sourceHandle];
		}

		/// <inheritdoc/>
		public EInputValueKind GetSourceKind(int sourceHandle)
		{
			if ((uint)sourceHandle >= (uint)sourceKinds.Count)
			{
				return EInputValueKind.None;
			}

			return sourceKinds[sourceHandle];
		}

		/// <inheritdoc/>
		public void GetSourceIds(List<string> results)
		{
			results.AddRange(sourceIds);
		}

		#endregion
	}
}
