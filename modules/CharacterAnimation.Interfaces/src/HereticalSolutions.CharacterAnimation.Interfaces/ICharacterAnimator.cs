using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Animation;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.CharacterAnimation
{
	/// <summary>
	/// The unified character-animation contract: a single per-frame seam that
	/// composes the three animation capabilities of the framework into one
	/// coherent pipeline over one skeleton.
	/// </summary>
	/// <remarks>
	/// <para>
	/// A character animation runs, per frame, as
	/// <c>skeletal clip → constraint passes → runtime IK → final pose</c>:
	/// </para>
	/// <list type="number">
	/// <item>
	/// <description>
	/// <strong>Skeletal playback.</strong> The <see cref="ClipSource"/>
	/// (<see cref="IAnimationSampler"/>; an Ozz-backed sampler in the
	/// implementation package) samples the clip at <c>time</c> into bone-local
	/// transforms on <see cref="Skeleton"/>.
	/// </description>
	/// </item>
	/// <item>
	/// <description>
	/// <strong>Constraint passes.</strong> The configured
	/// AnimationRetargeting passes (foot plant, chain fill, grip alignment,
	/// locator correction, …) apply constraints over the sampled result.
	/// </description>
	/// </item>
	/// <item>
	/// <description>
	/// <strong>Runtime IK.</strong> Each enabled <see cref="CharacterIkTarget"/>
	/// solves its bone chain with an IK solver against a world-space goal (for
	/// example a foot target produced by a physics raycast), overriding the
	/// constrained result where the target applies.
	/// </description>
	/// </item>
	/// <item>
	/// <description>
	/// <strong>Final pose.</strong> <see cref="Pose"/> holds the resulting
	/// bone-local and world transforms, ready for skinning by the engine.
	/// </description>
	/// </item>
	/// </list>
	/// <para>
	/// The implementation package owns the composition; this contract is the
	/// stable seam the engine (and any host) binds to. The skeleton is the
	/// shared representation: the same <see cref="SkeletonModel"/> the Ozz
	/// bridge produces, the retargeting passes map, and the IK chains solve.
	/// </para>
	/// </remarks>
	public interface ICharacterAnimator
	{
		/// <summary>
		/// The skeleton the character animates: bone hierarchy, bind (rest)
		/// poses, and the rest-world transforms the IK chains and constraint
		/// passes derive from.
		/// </summary>
		SkeletonModel Skeleton { get; }

		/// <summary>
		/// The skeletal clip source feeding the playback leg (an Ozz-backed
		/// sampler in the implementation package, or any
		/// <see cref="IAnimationSampler"/>).
		/// </summary>
		IAnimationSampler ClipSource { get; }

		/// <summary>
		/// The final evaluated pose of the last <see cref="Evaluate"/> call:
		/// bone-local transforms (<c>Local</c>) and the forward-kinematics world
		/// transforms (<c>WorldPositions</c> / <c>WorldRotations</c>) the engine
		/// skins from. Updated in place by <see cref="Evaluate"/>; not a new
		/// allocation per frame.
		/// </summary>
		PoseState Pose { get; }

		/// <summary>
		/// The registered runtime IK targets, in registration order.
		/// </summary>
		IReadOnlyList<CharacterIkTarget> IkTargets { get; }

		/// <summary>
		/// Registers a runtime IK target, replacing any existing target with the
		/// same <see cref="CharacterIkTarget.Label"/>. The host may mutate the
		/// target's goal fields (for example a per-frame foot-plant position from
		/// a physics raycast) in place between evaluations; the target is read
		/// each <see cref="Evaluate"/>.
		/// </summary>
		/// <param name="target">
		/// The target to register. Must carry a non-empty
		/// <see cref="CharacterIkTarget.Label"/> and at least two
		/// <see cref="CharacterIkTarget.ChainBoneIds"/>.
		/// </param>
		/// <exception cref="System.ArgumentNullException">
		/// <paramref name="target"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="System.ArgumentException">
		/// The target's label is null/empty, or it declares fewer than two chain
		/// bone ids.
		/// </exception>
		void SetIkTarget(CharacterIkTarget target);

		/// <summary>
		/// Removes the runtime IK target with the given label.
		/// </summary>
		/// <param name="label">The target label.</param>
		/// <returns><c>true</c> when a target with the label was removed.</returns>
		bool RemoveIkTarget(string label);

		/// <summary>
		/// Runs one frame of the unified pipeline at <c>time</c> seconds:
		/// skeletal sample → constraint passes → runtime IK → final pose,
		/// updating <see cref="Pose"/> in place.
		/// </summary>
		/// <param name="time">
		/// The clip time in seconds, clamped/wrapped to the clip duration by the
		/// clip source.
		/// </param>
		void Evaluate(float time);
	}
}