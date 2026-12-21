using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Curves;

namespace HereticalSolutions.Animation.Clips
{
	/// <summary>
	/// An animation clip: a set of channels plus event markers over a
	/// fixed duration in seconds. Plain data — sampling semantics live in
	/// <see cref="ClipSampler"/>/<see cref="ClipBlender"/>.
	/// </summary>
	/// <remarks>
	/// <see cref="Wrap"/> governs how sampling treats times outside
	/// [0, <see cref="Duration"/>] (loop modulo or clamp).
	/// <see cref="IsAdditive"/> marks the clip as baked deltas relative to
	/// the pose at <see cref="AdditiveReferenceTime"/> (see
	/// <see cref="ClipOps.MakeAdditive"/>); such clips are intended for
	/// additive layers in <see cref="ClipBlender"/>.
	/// </remarks>
	public sealed class AnimationClipData
	{
		/// <summary>Clip name (authoring/serialization aid).</summary>
		public string Name = string.Empty;

		/// <summary>Nominal frame rate of the clip in frames per second.</summary>
		public float FrameRate = 30f;

		/// <summary>Clip duration in seconds.</summary>
		public float Duration;

		/// <summary>Out-of-range behaviour applied to sampling times.</summary>
		public ECurveWrap Wrap = ECurveWrap.Clamp;

		/// <summary>The animated channels of this clip.</summary>
		public AnimationChannel[] Channels = new AnimationChannel[0];

		/// <summary>Event markers of this clip (raised by timelines).</summary>
		public ClipEvent[] Events = new ClipEvent[0];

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
