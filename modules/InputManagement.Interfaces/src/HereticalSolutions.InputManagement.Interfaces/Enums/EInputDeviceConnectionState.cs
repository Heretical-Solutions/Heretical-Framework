namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Connection state of a physical input device.
	/// </summary>
	public enum EInputDeviceConnectionState : byte
	{
		/// <summary>Device is not available.</summary>
		Disconnected = 0,

		/// <summary>Device is in the process of being initialized/identified.</summary>
		Connecting,

		/// <summary>Device is connected and functional.</summary>
		Connected,

		/// <summary>Device reported an error and cannot be used.</summary>
		Error,
	}
}
