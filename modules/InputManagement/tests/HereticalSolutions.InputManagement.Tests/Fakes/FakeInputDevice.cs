namespace HereticalSolutions.InputManagement.Tests
{
	/// <summary>
	/// Fake device for tests. Adds nothing over <see cref="InputDeviceState"/>
	/// except a public handle setter so the fake backend can assign handles
	/// before manager registration when a test needs deterministic events.
	/// </summary>
	public sealed class FakeInputDevice
		: InputDeviceState
	{
		public FakeInputDevice(
			string deviceId,
			string displayName,
			EDeviceClass deviceClass)
			: base(
				deviceId,
				displayName,
				deviceClass)
		{
		}

		/// <summary>Assigns the runtime handle (test setup).</summary>
		public void SetHandle(int handle)
		{
			Handle = handle;
		}

	}
}
