using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.CharacterAnimation
{
	/// <summary>
	/// A runtime IK target: a bone chain solved by an IK solver toward a
	/// world-space goal each frame — the runtime foot-plant (or hand, or neck)
	/// seam the engine drives from physics (for example a ground raycast).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="ChainBoneIds"/> is a contiguous parent-child run of bones,
	/// for example <c>[thigh, shin, foot]</c>. The chain solved by the IK stage
	/// is the run minus its last bone (the joints: <c>thigh, shin</c>); the last
	/// bone (<c>foot</c>) is the end effector whose world position is driven to
	/// <see cref="GoalPosition"/>. This mirrors the chain convention the
	/// AnimationRetargeting foot-plant/chain-fill passes use, so a runtime target
	/// and a baked constraint describe the same leg.
	/// </para>
	/// <para>
	/// The host registers the target once and then mutates the goal fields in
	/// place between evaluations (the goal is re-read every frame); the animator
	/// reads <see cref="Enabled"/>, the goal, and the solver selection each
	/// <c>Evaluate</c>. <see cref="Weight"/> blends the solved joint rotations
	/// back toward the constrained (pre-IK) result: 1 applies the solve fully,
	/// 0 leaves the pose untouched.
	/// </para>
	/// </remarks>
	public sealed class CharacterIkTarget
	{
		/// <summary>
		/// Stable identifier used to register/replace/remove this target on the
		/// animator (for example <c>"leftFoot"</c>). Required.
		/// </summary>
		public string Label;

		/// <summary>
		/// The contiguous parent-child bone run to solve, ending with the end
		/// effector (for example <c>[thigh, shin, foot]</c>). At least two ids.
		/// </summary>
		public string[] ChainBoneIds;

		/// <summary>
		/// The world-space goal the end effector is driven toward (for example a
		/// foot-plant position from a physics raycast). Mutated in place between
		/// evaluations.
		/// </summary>
		public Vector3 GoalPosition;

		/// <summary>
		/// When <c>true</c>, the end effector also lands <see cref="GoalRotation"/>.
		/// </summary>
		public bool HasRotationGoal;

		/// <summary>The world-space end-effector rotation goal (when <see cref="HasRotationGoal"/>).</summary>
		public Quaternion GoalRotation;

		/// <summary>
		/// Weight of the end-effector rotation goal (when <see cref="HasRotationGoal"/>).
		/// </summary>
		public float RotationGoalWeight = 1f;

		/// <summary>
		/// When <c>true</c>, the solver receives a pole hint
		/// (<see cref="PolePosition"/>) to resolve the chain's bend plane.
		/// </summary>
		public bool HasPole;

		/// <summary>The pole hint position (when <see cref="HasPole"/>).</summary>
		public Vector3 PolePosition;

		/// <summary>
		/// The IK solver selection for this chain. <see cref="EChainSolver.Auto"/>
		/// resolves to the analytic two-bone solver for a two-joint chain and
		/// FABRIK otherwise, matching the retargeting chain-fill convention.
		/// </summary>
		public EChainSolver Solver = EChainSolver.Auto;

		/// <summary>
		/// Blend weight of the solve: 1 applies the solved joint rotations fully,
		/// 0 leaves the constrained pose untouched, in-between slerps toward the
		/// constrained result. Default 1.
		/// </summary>
		public float Weight = 1f;

		/// <summary>
		/// When <c>false</c>, the IK stage skips this target (the constrained pose
		/// passes through). Default <c>true</c>.
		/// </summary>
		public bool Enabled = true;
	}
}