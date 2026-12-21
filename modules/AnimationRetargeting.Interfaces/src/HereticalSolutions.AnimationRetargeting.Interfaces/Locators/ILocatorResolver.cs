using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Locators
{
	/// <summary>
	/// Resolves locator world transforms: single-pose evaluation for the
	/// per-frame passes and whole-track baking (architecture doc §8).
	/// </summary>
	/// <remarks>
	/// The interface lives in the core assembly (not
	/// <c>Animation retargeting.Interfaces</c>) because its signatures
	/// consume core types (<see cref="LocatorTrack"/>,
	/// <see cref="SkeletonModel"/>, <see cref="PoseState"/>,
	/// <see cref="SampledTrack"/>) — the same seam decision as
	/// <see cref="Animation.IAnimationSampler"/>.
	/// </remarks>
	public interface ILocatorResolver
	{
		/// <summary>
		/// Resolves a locator's world track over the frames of
		/// <paramref name="sourceFrames"/>.
		/// </summary>
		/// <param name="def">The locator definition.</param>
		/// <param name="skeleton">
		/// The skeleton the locator's <see cref="LocatorDefinition.BoneId"/>
		/// refers to (unused for static/dynamic locators).
		/// </param>
		/// <param name="sourceFrames">
		/// The track supplying the per-frame poses (and the frame grid).
		/// </param>
		/// <returns>The baked world-space track.</returns>
		LocatorTrack Bake(
			LocatorDefinition def,
			SkeletonModel skeleton,
			SampledTrack sourceFrames);

		/// <summary>
		/// Evaluates a locator's world transform for one pose.
		/// </summary>
		/// <param name="def">The locator definition.</param>
		/// <param name="skeleton">
		/// The skeleton the locator's <see cref="LocatorDefinition.BoneId"/>
		/// refers to (unused for static/dynamic locators).
		/// </param>
		/// <param name="pose">
		/// The pose to evaluate against (world caches are refreshed on
		/// demand).
		/// </param>
		/// <param name="frame">
		/// Frame index (forwarded to the dynamic locator provider).
		/// </param>
		/// <param name="worldPos">Result: world-space position.</param>
		/// <param name="worldRot">Result: world-space rotation.</param>
		void Evaluate(
			LocatorDefinition def,
			SkeletonModel skeleton,
			PoseState pose,
			int frame,
			out Vector3 worldPos,
			out Quaternion worldRot);
	}
}
