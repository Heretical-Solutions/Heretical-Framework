namespace HereticalSolutions.InputManagement
{
	/// <summary>
	/// Optional device capability: adaptive/dynamic trigger resistance
	/// (DualSense). Discover via <c>device is IAdaptiveTriggerDevice</c>.
	/// </summary>
	public interface IAdaptiveTriggerDevice
	{
		/// <summary>Applies a resistance effect to a trigger.</summary>
		/// <param name="triggerIndex">0 = left, 1 = right.</param>
		/// <param name="startPosition">Effect start position 0..255 along the trigger travel.</param>
		/// <param name="force">Resistance force 0..255.</param>
		/// <returns>False if the device rejected the command.</returns>
		bool SetTriggerEffect(
			int triggerIndex,
			byte startPosition,
			byte force);

		/// <summary>Resets all triggers to default behavior.</summary>
		void ResetTriggers();
	}
}
