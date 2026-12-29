using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// A headless constraint pass that records its invocation, asserts the
	/// constraint stage seeded the <see cref="RetargetContext"/> correctly (the
	/// interop surface real AnimationRetargeting passes read), and writes a
	/// marker rotation onto a bone so the test can verify a constraint-stage
	/// modification survives into the final pose.
	/// </summary>
	public sealed class RecordingConstraintPass : IPass
	{
		/// <inheritdoc/>
		public string Name
		{
			get => "recording";
		}

		/// <inheritdoc/>
		public bool Enabled { get; set; } = true;

		/// <inheritdoc/>
		public int Order
		{
			get => 0;
		}

		/// <summary>The number of <see cref="Apply"/> invocations so far.</summary>
		public int ApplyCount { get; private set; }

		/// <summary>
		/// The marker rotation this pass writes onto <see cref="MarkerBoneId"/>.
		/// </summary>
		public Quaternion MarkerRotation { get; set; } = Quaternion.Identity;

		/// <summary>The bone this pass marks (default <c>hip</c>).</summary>
		public string MarkerBoneId { get; set; } = "hip";

		/// <summary>
		/// Whether the target world scratch matched the target pose's
		/// forward-kinematics world position at apply time (the constraint stage
		/// must FK-refresh the scratch before the passes run).
		/// </summary>
		public bool WorldScratchFresh { get; private set; }

		/// <summary>
		/// Whether the source pose carried the sampled clip (bone count matched
		/// the skeleton) at apply time.
		/// </summary>
		public bool SourcePoseSeeded { get; private set; }

		/// <summary>
		/// Whether the target pose carried the sampled clip (bone count matched
		/// the skeleton) at apply time.
		/// </summary>
		public bool TargetPoseSeeded { get; private set; }

		/// <inheritdoc/>
		public void Apply(PassContext ctx)
		{
			ApplyCount++;

			RetargetContext retarget = ctx.Retarget;

			PoseState source = retarget.SourcePose;

			PoseState target = retarget.TargetPose;

			SkeletonModel skeleton = target.Skeleton;

			SourcePoseSeeded = source.Local.Length == skeleton.BoneCount;

			TargetPoseSeeded = target.Local.Length == skeleton.BoneCount;

			int markerIndex = skeleton.IndexOf(MarkerBoneId);

			int checkIndex = skeleton.IndexOf("foot");

			if (checkIndex >= 0)
			{
				WorldScratchFresh = Vector3.Distance(
						retarget.TargetWorldPositions[checkIndex],
						target.WorldPositions[checkIndex])
					< 1e-4f;
			}

			if (markerIndex >= 0)
			{
				BonePose pose = target.Local[markerIndex];

				pose.LocalRotation = MarkerRotation;

				target.SetLocal(markerIndex, pose);
			}
		}
	}
}