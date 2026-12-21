using System;

namespace HereticalSolutions.AnimationRetargeting.Serialization
{
	/// <summary>
	/// DTO for a
	/// <see cref="HereticalSolutions.AnimationRetargeting.Passes.LayerMaskConfig"/>:
	/// the bone layer, mode, weight and reference of a layer mask pass.
	/// Primitive fields only; <see cref="Mode"/> and
	/// <see cref="Reference"/> are strings (ordinal, case-sensitive:
	/// <c>"OnlyLayer"</c> / <c>"ExcludeLayer"</c> and
	/// <c>"RestPose"</c> / <c>"SourceTrack"</c>).
	/// </summary>
	[Serializable]
	public sealed class LayerMaskConfigDto
	{
		/// <summary>
		/// The bone layer the pass masks with; <c>null</c> = the pass is
		/// a no-op.
		/// </summary>
		public BoneLayerDto Layer;

		/// <summary>
		/// Which side of the layer blends toward the reference (ordinal,
		/// case-sensitive).
		/// </summary>
		public string Mode;

		/// <summary>Per-run blend weight in [0, 1] (clamped).</summary>
		public float Weight;

		/// <summary>
		/// The pose masked bones blend toward (ordinal, case-sensitive).
		/// </summary>
		public string Reference;
	}
}
