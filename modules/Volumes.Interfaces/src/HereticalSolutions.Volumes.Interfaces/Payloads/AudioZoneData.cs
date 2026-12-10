namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// Payload contract for audio zones: reverb presets, ambience, gain.
	/// Data shape only; the audio engine consumes it.
	/// </summary>
	public sealed class AudioZoneData
	{
		/// <summary>Engine-specific zone/ambience identifier.</summary>
		public string ZoneId;

		/// <summary>Engine-specific reverb preset identifier (null = leave unchanged).</summary>
		public string ReverbPreset;

		/// <summary>Linear gain multiplier applied while inside the zone.</summary>
		public float Gain;

		/// <summary>
		/// World-space crossfade distance at the boundary (uses the shape's signed
		/// distance; blending policy is consumer-side). Zero = hard switch.
		/// </summary>
		public float CrossfadeRadius;

		public AudioZoneData()
		{
			ZoneId = null;
			ReverbPreset = null;
			Gain = 1f;
			CrossfadeRadius = 0f;
		}

		public AudioZoneData(string zoneId, string reverbPreset, float gain, float crossfadeRadius)
		{
			ZoneId = zoneId;
			ReverbPreset = reverbPreset;
			Gain = gain;
			CrossfadeRadius = crossfadeRadius;
		}
	}
}
