using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Retargeting;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math;

using NUnit.Framework;

namespace HereticalSolutions.AnimationRetargeting.Tests.Retargeting
{
	/// <summary>
	/// Fixture skeleton builders, mapping helpers, and assertion helpers
	/// for the retargeting tests.
	/// </summary>
	/// <remarks>
	/// All rigs are built through <see cref="SkeletonFactory"/> from
	/// hand-computed rest transforms; bone ids equal bone names for
	/// readability. Golden expectations are expressed with the same
	/// <see cref="Quaternion.CreateFromAxisAngle"/> primitives the fixtures
	/// use, so an assertion failure means the transfer math — not the
	/// fixture arithmetic — is off.
	/// </remarks>
	public static class RetargetTestRigs
	{
		/// <summary>Default comparison tolerance (rigid float32 residue).</summary>
		public const float TOLERANCE = 1e-5f;

		#region Rotation primitives

		/// <summary>Rotation about +X by <paramref name="degrees"/>.</summary>
		public static Quaternion RotX(float degrees)
		{
			return Quaternion.CreateFromAxisAngle(
				Vector3.UnitX,
				NumericsHelpers.DegToRad(degrees));
		}

		/// <summary>Rotation about +Y by <paramref name="degrees"/>.</summary>
		public static Quaternion RotY(float degrees)
		{
			return Quaternion.CreateFromAxisAngle(
				Vector3.UnitY,
				NumericsHelpers.DegToRad(degrees));
		}

		/// <summary>Rotation about +Z by <paramref name="degrees"/>.</summary>
		public static Quaternion RotZ(float degrees)
		{
			return Quaternion.CreateFromAxisAngle(
				Vector3.UnitZ,
				NumericsHelpers.DegToRad(degrees));
		}

		#endregion

		#region Builders

		/// <summary>
		/// One bone definition (deforming, retarget-enabled, unit rest
		/// scale).
		/// </summary>
		public static BoneDefinition Bone(
			string id,
			int parentIndex,
			Vector3 restLocalPosition,
			Quaternion restLocalRotation)
		{
			return new BoneDefinition
			{
				Id = id,
				Name = id,
				ParentIndex = parentIndex,
				RestLocalPosition = restLocalPosition,
				RestLocalRotation = restLocalRotation,
				RestLocalScale = Vector3.One,
				Role = BoneRole.Deforming,
				RetargetEnabled = true
			};
		}

		/// <summary>
		/// Builds a skeleton through <see cref="SkeletonFactory"/>;
		/// <paramref name="rootBoneId"/> names the single parent-less bone.
		/// </summary>
		public static SkeletonModel CreateRig(
			string rootBoneId,
			params BoneDefinition[] bones)
		{
			var factory = new SkeletonFactory();

			return factory.Create(
				new List<BoneDefinition>(bones),
				rootBoneId);
		}

		/// <summary>
		/// One bone definition with an explicit role and retarget flag
		/// (twist/helper fixtures).
		/// </summary>
		public static BoneDefinition Bone(
			string id,
			int parentIndex,
			Vector3 restLocalPosition,
			Quaternion restLocalRotation,
			BoneRole role,
			bool retargetEnabled = true)
		{
			BoneDefinition bone = Bone(id, parentIndex, restLocalPosition, restLocalRotation);

			bone.Role = role;
			bone.RetargetEnabled = retargetEnabled;

			return bone;
		}

		/// <summary>
		/// The angular distance (radians) between two orientations,
		/// sign-agnostic (2·acos(|dot|)).
		/// </summary>
		/// <summary>
		/// Sign-agnostic rotation angle between two quaternions:
		/// 2·atan2(|q_vec|, |q_w|) of the hemisphere-aligned delta. Stable
		/// near identity — the naive 2·acos(|dot|) sqrt-amplifies float
		/// noise near dot≈1 (observed: ~1e-7 dot-space Mono/CoreCLR
		/// divergence → ~7e-4 rad). NOTE: the often-cited chord form
		/// 2·atan2(|a−b|, |a+b|) is the S³ geodesic — HALF the rotation
		/// angle (quats are half-angle encoded); do not use it here.
		/// </summary>
		public static float AngleBetween(Quaternion a, Quaternion b)
		{
			a = Quaternion.Normalize(a);
			b = Quaternion.Normalize(b);

			// Delta rotation: d = a * b⁻¹.
			Quaternion d = Quaternion.Normalize(
				a * Quaternion.Inverse(b));

			// Hemisphere alignment (q and −q are the same rotation).
			float w = d.W < 0f ? -d.W : d.W;

			float vecMag = System.MathF.Sqrt(
				d.X * d.X + d.Y * d.Y + d.Z * d.Z);

			return 2f * System.MathF.Atan2(vecMag, w);
		}

		/// <summary>
		/// The angular magnitude (radians) of a quaternion's rotation from
		/// identity, sign-agnostic (0 when the quaternion is ±identity).
		/// </summary>
		public static float AngleFromIdentity(Quaternion q)
		{
			q = Quaternion.Normalize(q);

			float w = System.MathF.Min(System.MathF.Abs(q.W), 1f);

			return 2f * System.MathF.Acos(w);
		}

		/// <summary>A mapping entry at full weight.</summary>
		public static BoneMappingEntry Map(string sourceId, string targetId)
		{
			return new BoneMappingEntry
			{
				SourceBoneId = sourceId,
				TargetBoneId = targetId,
				Confidence = EMappingConfidence.Manual,
				Weight = 1f
			};
		}

		/// <summary>A mapping entry at a partial weight.</summary>
		public static BoneMappingEntry Map(
			string sourceId,
			string targetId,
			float weight)
		{
			return new BoneMappingEntry
			{
				SourceBoneId = sourceId,
				TargetBoneId = targetId,
				Confidence = EMappingConfidence.Manual,
				Weight = weight
			};
		}

		/// <summary>An empty profile with default root motion settings.</summary>
		public static BoneMappingProfile CreateProfile(
			params BoneMappingEntry[] entries)
		{
			return new BoneMappingProfile
			{
				Name = "Test profile",
				Entries = entries
			};
		}

		/// <summary>
		/// A rest-seeded pose for <paramref name="skeleton"/>.
		/// </summary>
		public static PoseState RestPose(SkeletonModel skeleton)
		{
			var pose = new PoseState(skeleton);

			pose.CaptureRestFrom(skeleton);

			return pose;
		}

		/// <summary>
		/// A fully wired context (default settings when
		/// <paramref name="settings"/> is <c>null</c>).
		/// </summary>
		public static RetargetContext CreateContext(
			SkeletonModel source,
			PoseState sourcePose,
			SkeletonModel target,
			PoseState targetPose,
			BoneMappingProfile profile,
			RetargetSettings settings = null)
		{
			return new RetargetContext
			{
				Source = source,
				SourcePose = sourcePose,
				Target = target,
				TargetPose = targetPose,
				Mapping = profile,
				Settings = settings ?? new RetargetSettings()
			};
		}

		/// <summary>Sets one bone's local rotation by bone id.</summary>
		public static void SetLocalRotation(
			PoseState pose,
			SkeletonModel skeleton,
			string boneId,
			Quaternion rotation)
		{
			int index = skeleton.IndexOf(boneId);

			Assert.GreaterOrEqual(index, 0, $"Bone '{boneId}' exists");

			BonePose bonePose = pose.Local[index];

			bonePose.LocalRotation = rotation;

			pose.SetLocal(index, bonePose);
		}

		/// <summary>Sets one bone's local position by bone id.</summary>
		public static void SetLocalPosition(
			PoseState pose,
			SkeletonModel skeleton,
			string boneId,
			Vector3 position)
		{
			int index = skeleton.IndexOf(boneId);

			Assert.GreaterOrEqual(index, 0, $"Bone '{boneId}' exists");

			BonePose bonePose = pose.Local[index];

			bonePose.LocalPosition = position;

			pose.SetLocal(index, bonePose);
		}

		#endregion

		#region Assertions

		/// <summary>
		/// Sign-agnostic quaternion comparison: asserts the normalized
		/// quaternions represent the same orientation (|dot| ≈ 1).
		/// </summary>
		public static void AssertRotation(
			Quaternion expected,
			Quaternion actual,
			string message)
		{
			float dot = System.MathF.Abs(
				Quaternion.Dot(
					Quaternion.Normalize(expected),
					Quaternion.Normalize(actual)));

			Assert.LessOrEqual(
				1f - dot,
				TOLERANCE,
				$"{message} — expected {expected}, actual {actual}");
		}

		/// <summary>Per-component vector comparison.</summary>
		public static void AssertVector(
			Vector3 expected,
			Vector3 actual,
			string message,
			float tolerance = TOLERANCE)
		{
			Assert.AreEqual(expected.X, actual.X, tolerance, message + " (X)");
			Assert.AreEqual(expected.Y, actual.Y, tolerance, message + " (Y)");
			Assert.AreEqual(expected.Z, actual.Z, tolerance, message + " (Z)");
		}

		#endregion
	}
}
