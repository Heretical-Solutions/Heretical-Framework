using HereticalSolutions.Animation.Curves;

namespace HereticalSolutions.Animation.Channels
{
	/// <summary>
	/// One animated property of one target: the binding address plus the
	/// curve carrying its values over time.
	/// </summary>
	/// <remarks>
	/// <b>Which curve slot a channel uses</b> — exactly one per property
	/// kind:
	/// <list type="bullet">
	/// <item><see cref="EChannelProperty.LocalPosition"/> →
	/// <see cref="Vec3"/></item>
	/// <item><see cref="EChannelProperty.LocalScale"/> →
	/// <see cref="Vec3"/></item>
	/// <item><see cref="EChannelProperty.LocalRotation"/> →
	/// <see cref="Quat"/></item>
	/// <item><see cref="EChannelProperty.Custom"/> → <see cref="Float"/>
	/// (scalar) or <see cref="Vec3"/> (vector) — both are allowed; which
	/// one is driven is decided by which slot is populated.</item>
	/// </list>
	/// The unused slots must stay <c>null</c>; the sampler skips slots it
	/// does not expect for the channel's property kind.
	/// </remarks>
	public sealed class AnimationChannel
	{
		/// <summary>Target address of this channel.</summary>
		public ChannelBinding Binding;

		/// <summary>
		/// Vector curve (position, scale, or custom-vector channels).
		/// </summary>
		public Vec3Curve Vec3;

		/// <summary>Rotation curve (rotation channels).</summary>
		public QuatCurve Quat;

		/// <summary>Scalar curve (custom-scalar channels).</summary>
		public FloatCurveT Float;

		/// <summary>
		/// When <c>false</c> the channel is skipped by sampling.
		/// </summary>
		public bool Enabled = true;
	}
}
