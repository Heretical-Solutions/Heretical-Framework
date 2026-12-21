namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Optional device capability: haptic feedback (rumble).
	/// Discover via <c>device is IHapticDevice</c>.
	/// </summary>
	public interface IHapticDevice
	{
		/// <summary>Simple dual-motor rumble.</summary>
		/// <param name="lowFrequency">Low-frequency motor intensity 0..1.</param>
		/// <param name="highFrequency">High-frequency motor intensity 0..1.</param>
		/// <param name="durationMs">Effect duration in milliseconds.</param>
		/// <returns>False if the effect could not be started.</returns>
		bool Rumble(
			float lowFrequency,
			float highFrequency,
			uint durationMs);

		/// <summary>Stops all running haptic effects.</summary>
		void StopHaptics();
	}
}
