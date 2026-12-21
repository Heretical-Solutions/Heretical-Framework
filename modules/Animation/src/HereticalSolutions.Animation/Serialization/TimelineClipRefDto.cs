using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.Animation.Timelines.TimelineClipRef"/>:
	/// one clip placement on a timeline track. Primitive fields only.
	/// </summary>
	[Serializable]
	public sealed class TimelineClipRefDto
	{
		/// <summary>
		/// Clip identifier resolved via the clip library. Ignored when
		/// <see cref="Embedded"/> is set. May be <c>null</c> (the ref is
		/// then skipped by evaluation).
		/// </summary>
		public string ClipId;

		/// <summary>
		/// Optional inline clip DTO; when non-<c>null</c> it takes
		/// precedence over <see cref="ClipId"/>.
		/// </summary>
		public ClipDto Embedded;

		/// <summary>Timeline time in seconds at which the clip begins.</summary>
		public float Start;

		/// <summary>
		/// Clip-local time in seconds that corresponds to
		/// <see cref="Start"/> on the timeline.
		/// </summary>
		public float Offset;

		/// <summary>
		/// Playback rate multiplier (clip-local Δt = timeline Δt × Speed).
		/// </summary>
		public float Speed;

		/// <summary>
		/// Blend weight, multiplied by the ease factor before blending.
		/// </summary>
		public float Weight;

		/// <summary>
		/// <c>true</c> applies the ref as an additive layer;
		/// <c>false</c> overrides.
		/// </summary>
		public bool Additive;

		/// <summary>
		/// Optional channel mask restricting which channels this ref
		/// affects; <c>null</c> = all channels pass.
		/// </summary>
		public ChannelMaskDto Mask;

		/// <summary>
		/// Seconds over which the effective weight ramps 0 →
		/// <see cref="Weight"/> at the start of the active interval.
		/// </summary>
		public float EaseIn;

		/// <summary>
		/// Seconds over which the effective weight ramps
		/// <see cref="Weight"/> → 0 at the end of the active interval.
		/// </summary>
		public float EaseOut;
	}
}
