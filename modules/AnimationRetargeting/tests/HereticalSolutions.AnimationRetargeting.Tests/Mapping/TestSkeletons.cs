using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Tests.Mapping
{
	/// <summary>
	/// Fixture skeleton builders for the mapping tests.
	/// </summary>
	/// <remarks>
	/// All rigs are built through <see cref="SkeletonFactory"/> with rest
	/// positions that give the hips a world height (the auto hips scale
	/// reads <see cref="SkeletonModel.HipsRestHeight"/>) and distinct
	/// proportions between rigs. Bone ids equal bone names for readability;
	/// the mapper consumes names, so fixtures exercise the name heuristics.
	/// </remarks>
	public static class TestSkeletons
	{
		#region Generic builder

		/// <summary>
		/// Builds a skeleton from (id, parent, position) tuples. The root
		/// tuple's parent is ignored (<c>null</c> selects the root).
		/// </summary>
		public static SkeletonModel Build(
			params (string Id, string Parent, Vector3 Position)[] bones)
		{
			var definitions = new List<BoneDefinition>(bones.Length);

			var indexById = new Dictionary<string, int>();

			for (int i = 0; i < bones.Length; i++)
			{
				string parent = bones[i].Parent;

				int parentIndex =
					parent != null && indexById.TryGetValue(parent, out int found)
						? found
						: -1;

				indexById[bones[i].Id] = i;

				definitions.Add(
					new BoneDefinition
					{
						Id = bones[i].Id,
						Name = bones[i].Id,
						ParentIndex = parentIndex,
						RestLocalPosition = bones[i].Position,
						RestLocalRotation = Quaternion.Identity,
						RestLocalScale = Vector3.One,
						Role = BoneRole.Deforming,
						RetargetEnabled = true
					});
			}

			var factory = new SkeletonFactory();

			return factory.Create(definitions, bones[0].Id);
		}

		#endregion

		#region Humanoid fixture rigs

		/// <summary>
		/// Mixamo-named humanoid rig (hips, 3-link spine, neck, head, full
		/// arms with one thumb link per hand, legs with toes).
		/// Hips rest height: 1.0.
		/// </summary>
		public static SkeletonModel BuildMixamoRig()
		{
			return Build(
				("mixamorig:Hips", null, new Vector3(0f, 1.0f, 0f)),
				("mixamorig:Spine", "mixamorig:Hips", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Spine1", "mixamorig:Spine", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Spine2", "mixamorig:Spine1", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Neck", "mixamorig:Spine2", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Head", "mixamorig:Neck", new Vector3(0f, 0.10f, 0f)),

				("mixamorig:LeftShoulder", "mixamorig:Spine2", new Vector3(0.05f, 0.10f, 0f)),
				("mixamorig:LeftArm", "mixamorig:LeftShoulder", new Vector3(0.10f, 0f, 0f)),
				("mixamorig:LeftForeArm", "mixamorig:LeftArm", new Vector3(0.25f, 0f, 0f)),
				("mixamorig:LeftHand", "mixamorig:LeftForeArm", new Vector3(0.25f, 0f, 0f)),
				("mixamorig:LeftHandThumb1", "mixamorig:LeftHand", new Vector3(0.05f, 0f, 0f)),

				("mixamorig:RightShoulder", "mixamorig:Spine2", new Vector3(-0.05f, 0.10f, 0f)),
				("mixamorig:RightArm", "mixamorig:RightShoulder", new Vector3(-0.10f, 0f, 0f)),
				("mixamorig:RightForeArm", "mixamorig:RightArm", new Vector3(-0.25f, 0f, 0f)),
				("mixamorig:RightHand", "mixamorig:RightForeArm", new Vector3(-0.25f, 0f, 0f)),
				("mixamorig:RightHandThumb1", "mixamorig:RightHand", new Vector3(-0.05f, 0f, 0f)),

				("mixamorig:LeftUpLeg", "mixamorig:Hips", new Vector3(0.10f, -0.05f, 0f)),
				("mixamorig:LeftLeg", "mixamorig:LeftUpLeg", new Vector3(0f, -0.40f, 0f)),
				("mixamorig:LeftFoot", "mixamorig:LeftLeg", new Vector3(0f, -0.45f, 0f)),
				("mixamorig:LeftToeBase", "mixamorig:LeftFoot", new Vector3(0f, 0f, 0.15f)),

				("mixamorig:RightUpLeg", "mixamorig:Hips", new Vector3(-0.10f, -0.05f, 0f)),
				("mixamorig:RightLeg", "mixamorig:RightUpLeg", new Vector3(0f, -0.40f, 0f)),
				("mixamorig:RightFoot", "mixamorig:RightLeg", new Vector3(0f, -0.45f, 0f)),
				("mixamorig:RightToeBase", "mixamorig:RightFoot", new Vector3(0f, 0f, 0.15f)));
		}

		/// <summary>
		/// Biped-named humanoid rig ("Bip01 …"), same coverage as the Mixamo
		/// fixture plus a "L Finger0" thumb link. Hips rest height: 0.8
		/// (deliberately different proportions).
		/// </summary>
		public static SkeletonModel BuildBipedRig()
		{
			return Build(
				("Bip01 Pelvis", null, new Vector3(0f, 0.8f, 0f)),
				("Bip01 Spine", "Bip01 Pelvis", new Vector3(0f, 0.08f, 0f)),
				("Bip01 Spine1", "Bip01 Spine", new Vector3(0f, 0.08f, 0f)),
				("Bip01 Spine2", "Bip01 Spine1", new Vector3(0f, 0.08f, 0f)),
				("Bip01 Neck", "Bip01 Spine2", new Vector3(0f, 0.08f, 0f)),
				("Bip01 Head", "Bip01 Neck", new Vector3(0f, 0.08f, 0f)),

				("Bip01 L Clavicle", "Bip01 Spine2", new Vector3(0.04f, 0.08f, 0f)),
				("Bip01 L UpperArm", "Bip01 L Clavicle", new Vector3(0.08f, 0f, 0f)),
				("Bip01 L Forearm", "Bip01 L UpperArm", new Vector3(0.20f, 0f, 0f)),
				("Bip01 L Hand", "Bip01 L Forearm", new Vector3(0.20f, 0f, 0f)),
				("Bip01 L Finger0", "Bip01 L Hand", new Vector3(0.04f, 0f, 0f)),

				("Bip01 R Clavicle", "Bip01 Spine2", new Vector3(-0.04f, 0.08f, 0f)),
				("Bip01 R UpperArm", "Bip01 R Clavicle", new Vector3(-0.08f, 0f, 0f)),
				("Bip01 R Forearm", "Bip01 R UpperArm", new Vector3(-0.20f, 0f, 0f)),
				("Bip01 R Hand", "Bip01 R Forearm", new Vector3(-0.20f, 0f, 0f)),
				("Bip01 R Finger0", "Bip01 R Hand", new Vector3(-0.04f, 0f, 0f)),

				("Bip01 L Thigh", "Bip01 Pelvis", new Vector3(0.08f, -0.04f, 0f)),
				("Bip01 L Calf", "Bip01 L Thigh", new Vector3(0f, -0.32f, 0f)),
				("Bip01 L Foot", "Bip01 L Thigh", new Vector3(0f, -0.36f, 0f)),
				("Bip01 L Toe0", "Bip01 L Foot", new Vector3(0f, 0f, 0.12f)),

				("Bip01 R Thigh", "Bip01 Pelvis", new Vector3(-0.08f, -0.04f, 0f)),
				("Bip01 R Calf", "Bip01 R Thigh", new Vector3(0f, -0.32f, 0f)),
				("Bip01 R Foot", "Bip01 R Thigh", new Vector3(0f, -0.36f, 0f)),
				("Bip01 R Toe0", "Bip01 R Foot", new Vector3(0f, 0f, 0.12f)));
		}

		/// <summary>
		/// Minimal custom rig with deliberately un-guessable bone names and
		/// an unmapped non-deforming locator. Hips rest height: 0.5.
		/// </summary>
		public static SkeletonModel BuildMinimalCustomRig()
		{
			SkeletonModel model = Build(
				("root", null, new Vector3(0f, 1f, 0f)),
				("basin", "root", new Vector3(0f, -0.5f, 0f)),
				("torso", "basin", new Vector3(0f, 0.30f, 0f)),
				("skull", "torso", new Vector3(0f, 0.25f, 0f)),
				("weapon_socket", "torso", new Vector3(0.20f, 0f, 0f)));

			// The attachment point is a locator: it must not count as an
			// unmapped deforming bone in validation.
			model.Bones[model.IndexOf("weapon_socket")].Role = BoneRole.Locator;

			return model;
		}

		#endregion

		#region Specialized fixture rigs

		/// <summary>
		/// Rig with duplicate-ish "Shoulder" names: the clavicle sense
		/// (parent of the upper arm) and the arm sense (parent of the
		/// forearm). Topology fully disambiguates both. Mixamo-style names
		/// pair with <see cref="BuildShoulderAmbiguousTargetRig"/> so the
		/// synonym pass (not exact matching) does the work.
		/// </summary>
		public static SkeletonModel BuildShoulderAmbiguousRig()
		{
			return Build(
				("mixamorig:Hips", null, new Vector3(0f, 1f, 0f)),
				("mixamorig:Spine", "mixamorig:Hips", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Spine1", "mixamorig:Spine", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:Spine2", "mixamorig:Spine1", new Vector3(0f, 0.10f, 0f)),
				("mixamorig:LeftShoulder", "mixamorig:Spine2", new Vector3(0.05f, 0.10f, 0f)),
				("Shoulder", "mixamorig:LeftShoulder", new Vector3(0.10f, 0f, 0f)),
				("mixamorig:LeftForeArm", "Shoulder", new Vector3(0.25f, 0f, 0f)),
				("mixamorig:LeftHand", "mixamorig:LeftForeArm", new Vector3(0.25f, 0f, 0f)));
		}

		/// <inheritdoc cref="BuildShoulderAmbiguousRig"/>
		public static SkeletonModel BuildShoulderAmbiguousTargetRig()
		{
			return Build(
				("Bip01 Pelvis", null, new Vector3(0f, 1f, 0f)),
				("Bip01 Spine", "Bip01 Pelvis", new Vector3(0f, 0.10f, 0f)),
				("Bip01 Spine1", "Bip01 Spine", new Vector3(0f, 0.10f, 0f)),
				("Bip01 Spine2", "Bip01 Spine1", new Vector3(0f, 0.10f, 0f)),
				("Bip01 L Clavicle", "Bip01 Spine2", new Vector3(0.05f, 0.10f, 0f)),
				("Bip01 L UpperArm", "Bip01 L Clavicle", new Vector3(0.10f, 0f, 0f)),
				("Bip01 L Forearm", "Bip01 L UpperArm", new Vector3(0.25f, 0f, 0f)),
				("Bip01 L Hand", "Bip01 L Forearm", new Vector3(0.25f, 0f, 0f)));
		}

		/// <summary>
		/// Rig where a "shoulder"-named bone has no upperarm relatives at
		/// all: no topology hint exists, so the prefer-clavicle rule applies
		/// at Low confidence with an ambiguity note. Mixamo-style names pair
		/// with <see cref="BuildShoulderNoTopologyTargetRig"/> so the synonym
		/// pass does the work.
		/// </summary>
		public static SkeletonModel BuildShoulderNoTopologyRig()
		{
			// The ambiguous "LeftShoulder" hangs off an un-typed "Torso"
			// bone and its child is un-typed too: no spine-chain parent, no
			// ambiguous parent, no arm child → genuinely hint-free.
			return Build(
				("mixamorig:Hips", null, new Vector3(0f, 1f, 0f)),
				("mixamorig:Torso", "mixamorig:Hips", new Vector3(0f, 0.20f, 0f)),
				("mixamorig:LeftShoulder", "mixamorig:Torso", new Vector3(0.05f, 0.10f, 0f)),
				("mixamorig:LeftProp", "mixamorig:LeftShoulder", new Vector3(0.30f, 0f, 0f)));
		}

		/// <inheritdoc cref="BuildShoulderNoTopologyRig"/>
		public static SkeletonModel BuildShoulderNoTopologyTargetRig()
		{
			return Build(
				("Bip01 Pelvis", null, new Vector3(0f, 1f, 0f)),
				("Bip01 Torso", "Bip01 Pelvis", new Vector3(0f, 0.20f, 0f)),
				("Bip01 L Clavicle", "Bip01 Torso", new Vector3(0.05f, 0.10f, 0f)),
				("Bip01 L Prop", "Bip01 L Clavicle", new Vector3(0.30f, 0f, 0f)));
		}

		/// <summary>
		/// Rig pair whose normalized names collide: "Bip01 Spine1" and
		/// "Bip01 Spine 1" normalize identically, so both source bones claim
		/// the same target bone at equal (High) confidence.
		/// </summary>
		public static SkeletonModel BuildNormalizedCollisionRig()
		{
			return Build(
				("Bip01 Pelvis", null, new Vector3(0f, 1f, 0f)),
				("Bip01 Spine1", "Bip01 Pelvis", new Vector3(0f, 0.10f, 0f)),
				("Bip01 Spine 1", "Bip01 Spine1", new Vector3(0f, 0.10f, 0f)));
		}

		/// <summary>
		/// Rig pair for the structural pass: both rigs have two single-child
		/// filler bones between the mapped spine and neck endpoints; the
		/// fillers carry un-guessable names.
		/// </summary>
		public static SkeletonModel BuildStructuralSourceRig()
		{
			return Build(
				("src_root", null, Vector3.Zero),
				("hips", "src_root", new Vector3(0f, 1f, 0f)),
				("spine", "hips", new Vector3(0f, 0.10f, 0f)),
				("link_x", "spine", new Vector3(0f, 0.10f, 0f)),
				("link_y", "link_x", new Vector3(0f, 0.10f, 0f)),
				("neck", "link_y", new Vector3(0f, 0.10f, 0f)),
				("head", "neck", new Vector3(0f, 0.10f, 0f)));
		}

		/// <inheritdoc cref="BuildStructuralSourceRig"/>
		public static SkeletonModel BuildStructuralTargetRig()
		{
			return Build(
				("tgt_root", null, Vector3.Zero),
				("pelvis", "tgt_root", new Vector3(0f, 1f, 0f)),
				("spine", "pelvis", new Vector3(0f, 0.10f, 0f)),
				("spine_extra_a", "spine", new Vector3(0f, 0.10f, 0f)),
				("spine_extra_b", "spine_extra_a", new Vector3(0f, 0.10f, 0f)),
				("neck", "spine_extra_b", new Vector3(0f, 0.10f, 0f)),
				("head", "neck", new Vector3(0f, 0.10f, 0f)));
		}

		/// <summary>
		/// Structural negative fixture: the source filler chain is strict
		/// single-child, but the target chain ends in a branch (the target
		/// "neck" endpoint has a sibling), so no structural mapping may
		/// happen.
		/// </summary>
		public static SkeletonModel BuildStructuralBranchSourceRig()
		{
			return Build(
				("hips", null, new Vector3(0f, 1f, 0f)),
				("spine", "hips", new Vector3(0f, 0.10f, 0f)),
				("link_a", "spine", new Vector3(0f, 0.10f, 0f)),
				("neck", "link_a", new Vector3(0f, 0.10f, 0f)));
		}

		/// <inheritdoc cref="BuildStructuralBranchSourceRig"/>
		public static SkeletonModel BuildStructuralBranchTargetRig()
		{
			return Build(
				("pelvis", null, new Vector3(0f, 1f, 0f)),
				("spine", "pelvis", new Vector3(0f, 0.10f, 0f)),
				("extra_a", "spine", new Vector3(0f, 0.10f, 0f)),
				("neck", "extra_a", new Vector3(0f, 0.05f, 0f)),
				("neck_side", "extra_a", new Vector3(0.05f, 0.05f, 0f)));
		}

		/// <summary>
		/// Hierarchy conflict fixture: source (hips → torso → limb) vs
		/// target (pelvis → chest → shoulder); mapping (hips→pelvis,
		/// torso→shoulder, limb→chest) violates the mapped-ancestor rule for
		/// the limb (its target "chest" does not descend from the torso's
		/// target "shoulder").
		/// </summary>
		public static SkeletonModel BuildConflictSourceRig()
		{
			return Build(
				("hips", null, new Vector3(0f, 1f, 0f)),
				("torso", "hips", new Vector3(0f, 0.30f, 0f)),
				("limb", "torso", new Vector3(0f, 0.30f, 0f)));
		}

		/// <inheritdoc cref="BuildConflictSourceRig"/>
		public static SkeletonModel BuildConflictTargetRig()
		{
			return Build(
				("pelvis", null, new Vector3(0f, 1f, 0f)),
				("chest", "pelvis", new Vector3(0f, 0.30f, 0f)),
				("shoulder", "chest", new Vector3(0.20f, 0.10f, 0f)));
		}

		#endregion
	}
}
