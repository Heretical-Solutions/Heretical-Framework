using System;

namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Descriptive information about a device: who made it, how it is
	/// connected, battery level where known.
	/// </summary>
	[Serializable]
	public struct DeviceMetadata
	{
		/// <summary>Manufacturer name (e.g. "Sony", "Microsoft", "Valve").</summary>
		public string Manufacturer;

		/// <summary>Product/model name (e.g. "DualSense", "Xbox Elite Series 2").</summary>
		public string ProductName;

		/// <summary>Connection transport (e.g. "USB", "Bluetooth", "Virtual").</summary>
		public string ConnectionType;

		/// <summary>Backend-specific serial or instance identifier, if any.</summary>
		public string SerialId;

		/// <summary>
		/// USB vendor id, or 0 when unknown/not applicable. Combined with
		/// <see cref="ProductId"/> this identifies the exact hardware and, for
		/// multi-mode pads, which USB mode the device is presenting in.
		/// </summary>
		public ushort VendorId;

		/// <summary>USB product id, or 0 when unknown/not applicable.</summary>
		public ushort ProductId;

		/// <summary>Battery level 0..1, or -1 when unknown/not applicable.</summary>
		public float BatteryLevel;

		/// <summary>Default metadata for devices whose details are unknown.</summary>
		public static DeviceMetadata CreateDefault(string productName)
		{
			return new DeviceMetadata
			{
				Manufacturer = "Unknown",
				ProductName = productName ?? "Unknown",
				ConnectionType = "Unknown",
				SerialId = string.Empty,
				VendorId = 0,
				ProductId = 0,
				BatteryLevel = -1f,
			};
		}
	}
}
