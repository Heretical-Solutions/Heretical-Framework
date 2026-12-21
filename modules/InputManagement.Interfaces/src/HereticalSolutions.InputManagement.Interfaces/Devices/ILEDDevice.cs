namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Optional device capability: controllable LED / lightbar
	/// (DualShock/DualSense). Discover via <c>device is ILEDDevice</c>.
	/// </summary>
	public interface ILEDDevice
	{
		/// <summary>Sets the LED color.</summary>
		/// <returns>False if the device rejected the command.</returns>
		bool SetLEDColor(
			byte red,
			byte green,
			byte blue);

		/// <summary>Sets the LED color with explicit brightness.</summary>
		/// <returns>False if the device rejected the command.</returns>
		bool SetLEDColor(
			byte red,
			byte green,
			byte blue,
			byte brightness);

		/// <summary>Turns the LED off.</summary>
		void TurnOffLED();
	}
}
