using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Automatic bone mapping between two skeletons plus profile validation.
	/// </summary>
	/// <remarks>
	/// Deviation from the architecture §5 sketch: this interface lives in
	/// the core assembly (next to the skeleton types), not in
	/// <c>Heretical.AnimationRetargeting.Interfaces</c>, because the
	/// signatures consume the core <see cref="SkeletonModel"/> and the
	/// <c>.Interfaces</c> assembly deliberately does not reference the core
	/// assembly (same precedent as
	/// <see cref="AnimationRetargeting.Animation.IAnimationSampler"/>).
	/// </remarks>
	public interface IBoneMapper
	{
		/// <summary>
		/// Auto-maps source→target; never throws on odd input, marks
		/// confidence per entry. An optional preset profile seeds manual
		/// mappings before the heuristics run.
		/// </summary>
		/// <param name="source">The skeleton the animation comes from.</param>
		/// <param name="target">The skeleton the animation is retargeted to.</param>
		/// <param name="preset">
		/// Optional preset profile; entries whose bone ids exist on both
		/// skeletons are copied with their confidence preserved.
		/// </param>
		/// <returns>
		/// A profile with one entry per source bone (unmapped entries carry
		/// a <c>null</c> target id), fingerprints, and the automatic hips
		/// translation scale.
		/// </returns>
		BoneMappingProfile AutoMap(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile preset = null);

		/// <summary>
		/// Validates a mapping profile against a source/target skeleton
		/// pair: coverage, unmapped retarget-enabled deforming bones,
		/// ambiguous-match passthrough, and hierarchy conflicts.
		/// </summary>
		MappingValidationReport Validate(
			SkeletonModel source,
			SkeletonModel target,
			BoneMappingProfile profile);
	}
}
