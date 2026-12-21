using HereticalSolutions.Animation.Clips;

namespace HereticalSolutions.AnimationRetargeting.Layers
{
	/// <summary>
	/// Additive-bake entry points for the retargeting domain.
	/// </summary>
	/// <remarks>
	/// Baked retarget clips hold absolute target-bone locals
	/// (<see cref="AnimationClipData"/> channels are per-bone local TRS),
	/// so an additive bake is the delta from the pose evaluated at the
	/// reference time: scalars/vectors subtract, quaternions right-compose
	/// the inverse reference (<c>q · qRef⁻¹</c>) — see
	/// <see cref="ClipOps.MakeAdditive"/>. Applying the baked result as a
	/// full-weight additive layer over the pose at
	/// <see cref="AnimationClipData.AdditiveReferenceTime"/> reproduces the
	/// original values (the additive identity).
	/// </remarks>
	public static class AdditiveBake
	{
		/// <summary>
		/// Bakes <paramref name="bakedClip"/> into additive form relative to
		/// the pose at <paramref name="referenceTime"/> (typically frame 0 of
		/// a reference/idle clip, or the retargeted rest frame). The result
		/// is a new clip; the source is never mutated.
		/// </summary>
		public static AnimationClipData BakeAdditive(
			AnimationClipData bakedClip,
			float referenceTime)
		{
			return ClipOps.MakeAdditive(bakedClip, referenceTime);
		}

		/// <summary>
		/// Evaluates a base clip plus layers (override or additive) into a
		/// <see cref="PoseAccumulator"/>. Thin convenience over
		/// <see cref="ClipBlender"/> for the retargeting bake pipeline and
		/// headless tests.
		/// </summary>
		public static PoseAccumulator EvaluateToAccumulator(
			AnimationClipData baseClip,
			float baseTime,
			params BlendLayer[] layers)
		{
			var blender = new ClipBlender();

			var accumulator = new PoseAccumulator();

			blender.Blend(
				baseClip,
				baseTime,
				layers,
				accumulator);

			return accumulator;
		}

		/// <summary>
		/// Extracts the [t0, t1] range of <paramref name="clip"/> as a new
		/// clip (boundary-exact, keys shifted to start at 0, events inside
		/// the range kept and shifted). Delegates to
		/// <see cref="ClipOps.ExtractRange"/>; additive flags are preserved.
		/// </summary>
		public static AnimationClipData ExtractRange(
			AnimationClipData clip,
			float t0,
			float t1,
			string newName)
		{
			return ClipOps.ExtractRange(clip, t0, t1, newName);
		}
	}
}
