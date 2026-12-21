using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// DTO for one animation channel: the binding address plus the curves
	/// that carry its values. Primitive fields only; the property kind is
	/// a string for wire readability (ordinal, case-sensitive:
	/// <c>"LocalPosition"</c>, <c>"LocalRotation"</c>,
	/// <c>"LocalScale"</c>, <c>"Custom"</c>).
	/// </summary>
	/// <remarks>
	/// Exactly the curve slots the channel populates are non-<c>null</c>;
	/// unused slots are <c>null</c> (mirrors
	/// <see cref="HereticalSolutions.Animation.Channels.AnimationChannel"/>
	/// slot discipline).
	/// </remarks>
	[Serializable]
	public sealed class ChannelDto
	{
		/// <summary>Target identifier (bone id, node path, …).</summary>
		public string TargetId;

		/// <summary>
		/// Property kind tag (ordinal, case-sensitive):
		/// <c>"LocalPosition"</c>, <c>"LocalRotation"</c>,
		/// <c>"LocalScale"</c> or <c>"Custom"</c>.
		/// </summary>
		public string Property;

		/// <summary>
		/// Consumer-defined property name when
		/// <see cref="Property"/> is <c>"Custom"</c>; <c>null</c>
		/// otherwise.
		/// </summary>
		public string CustomProperty;

		/// <summary>
		/// When <c>false</c> the channel is skipped by sampling.
		/// </summary>
		public bool Enabled;

		/// <summary>
		/// Vector curve DTO (position/scale/custom-vector channels);
		/// <c>null</c> when the channel has no vector curve.
		/// </summary>
		public CurveDto Vec3;

		/// <summary>
		/// Rotation curve DTO (rotation channels); <c>null</c> when the
		/// channel has no rotation curve.
		/// </summary>
		public CurveDto Quat;

		/// <summary>
		/// Scalar curve DTO (custom-scalar channels); <c>null</c> when
		/// the channel has no scalar curve.
		/// </summary>
		public CurveDto Float;
	}
}
