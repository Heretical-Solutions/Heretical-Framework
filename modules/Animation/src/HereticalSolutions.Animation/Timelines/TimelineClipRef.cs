using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;

namespace HereticalSolutions.Animation.Timelines
{
	/// <summary>
	/// One clip placement on a timeline track: which clip plays, where on
	/// the timeline it starts, how clip-local time maps to timeline time
	/// (<see cref="Offset"/>/<see cref="Speed"/>), and how strongly it
	/// blends (<see cref="Weight"/>, <see cref="EaseIn"/>/
	/// <see cref="EaseOut"/>).
	/// </summary>
	/// <remarks>
	/// The clip is resolved from <see cref="Embedded"/> when that is
	/// non-<c>null</c> (it takes precedence), otherwise from
	/// <see cref="ClipId"/> via the
	/// <see cref="IAnimationClipLibrary"/> passed to
	/// <see cref="TimelineInstance.Update"/>. A ref whose id is not
	/// registered is skipped (no throw).
	/// </remarks>
	public sealed class TimelineClipRef
	{
		/// <summary>
		/// Clip identifier resolved via the
		/// <see cref="IAnimationClipLibrary"/>. Ignored when
		/// <see cref="Embedded"/> is set. May be <c>null</c> (the ref is
		/// then skipped).
		/// </summary>
		public string ClipId;

		/// <summary>
		/// Optional inline clip. When non-<c>null</c> it takes precedence
		/// over <see cref="ClipId"/>.
		/// </summary>
		public AnimationClipData Embedded;

		/// <summary>Timeline time in seconds at which the clip begins.</summary>
		public float Start;

		/// <summary>
		/// Clip-local time in seconds that corresponds to
		/// <see cref="Start"/> on the timeline (the clip-local time at the
		/// start of the interval).
		/// </summary>
		public float Offset;

		/// <summary>
		/// Playback rate multiplier: clip-local time advances at
		/// <c>timeline Δt × Speed</c>, so the ref's active interval is
		/// <c>clip.Duration / Speed</c> seconds long. Must be positive;
		/// a non-positive value makes the ref inert (skipped).
		/// </summary>
		public float Speed = 1f;

		/// <summary>
		/// Blend weight, multiplied by the ease factor before blending.
		/// </summary>
		public float Weight = 1f;

		/// <summary>
		/// When <c>true</c> the ref is applied as an additive layer
		/// (<see cref="ClipBlender"/> additive semantics — the clip must
		/// be baked additive); when <c>false</c> it overrides.
		/// </summary>
		public bool Additive;

		/// <summary>
		/// Optional mask restricting which channels this ref affects;
		/// <c>null</c> = all channels pass.
		/// </summary>
		public ChannelMask Mask;

		/// <summary>
		/// Duration in seconds over which the effective weight ramps
		/// linearly from 0 to <see cref="Weight"/> at the start of the
		/// ref's active interval. 0 disables the ramp.
		/// </summary>
		public float EaseIn;

		/// <summary>
		/// Duration in seconds over which the effective weight ramps
		/// linearly from <see cref="Weight"/> to 0 at the end of the
		/// ref's active interval. 0 disables the ramp.
		/// </summary>
		public float EaseOut;
	}
}
