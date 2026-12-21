using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for an
	/// <see cref="HereticalSolutions.Animation.Clips.AnimationClipData"/>:
	/// channels plus event markers over a fixed duration. Primitive fields
	/// only; <see cref="Wrap"/> is a string (ordinal, case-sensitive:
	/// <c>"Clamp"</c> or <c>"Loop"</c>).
	/// </summary>
	[Serializable]
	public sealed class ClipDto
	{
		/// <summary>Clip name (authoring/serialization aid).</summary>
		public string Name;

		/// <summary>Nominal frame rate of the clip in frames per second.</summary>
		public float FrameRate;

		/// <summary>Clip duration in seconds.</summary>
		public float Duration;

		/// <summary>
		/// Out-of-range sampling behaviour: <c>"Clamp"</c> or
		/// <c>"Loop"</c> (ordinal, case-sensitive).
		/// </summary>
		public string Wrap;

		/// <summary>The animated channels of this clip.</summary>
		public ChannelDto[] Channels;

		/// <summary>Event markers of this clip.</summary>
		public ClipEventDto[] Events;

		/// <summary>
		/// <c>true</c> when the channel values are baked deltas from the
		/// pose at <see cref="AdditiveReferenceTime"/> instead of absolute
		/// pose values.
		/// </summary>
		public bool IsAdditive;

		/// <summary>
		/// Clip-local reference time the additive deltas were baked
		/// against. Meaningful only when <see cref="IsAdditive"/>.
		/// </summary>
		public float AdditiveReferenceTime;
	}
}
