using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math.Unity;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity
{
	/// <summary>
	/// Unity-side adapter around a rigged <see cref="GameObject"/> hierarchy:
	/// builds an engine-free <see cref="SkeletonModel"/> from the transform
	/// tree and pushes/pulls <see cref="PoseState"/> data onto it
	/// (architecture doc §9.1).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Bone id convention:</b> a bone's id is its transform path relative
	/// to <see cref="RootTransform"/> (e.g. <c>"Hips/Spine"</c>); the root
	/// bone's id is the root transform's <em>name</em> (the empty id is
	/// rejected by <see cref="SkeletonFactory"/>, so the name stands in for
	/// it — resolution special-cases it back to the root transform, see
	/// <see cref="ResolveBoneTransform"/>). A consequence: a direct child
	/// named exactly like the root collides with the root's id and fails
	/// the build (duplicate id), and renaming the root after a build
	/// invalidates the model — call <see cref="BuildModel"/> again.
	/// </para>
	/// <para>
	/// <b>Rest capture:</b> <see cref="BuildModel"/> captures the hierarchy's
	/// CURRENT local TRS as the rest pose. The capture is strictly
	/// read-only: no transform is written, no prefab instance is reverted —
	/// pose the rig into the desired rest pose (e.g. via a sampler or
	/// manually) before building.
	/// </para>
	/// <para>
	/// <b>Roles:</b> a transform listed in any
	/// <see cref="SkinnedMeshRenderer.bones"/> array under the root builds
	/// as <see cref="BoneRole.Deforming"/>; every other transform builds as
	/// <see cref="BoneRole.Locator"/>. Rigs without skinned renderers
	/// therefore produce all-Locator skeletons — retargeting itself does
	/// not depend on the role (only <see cref="BoneRole.Helper"/> follow
	/// behavior does).
	/// </para>
	/// </remarks>
	[AddComponentMenu("Heretical/Animation Retargeting/Retarget Skeleton")]
	public class RetargetSkeletonComponent : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Rig root the skeleton is built from. Defaults to this " +
			"GameObject's own transform.")]
		private Transform _root;

		[SerializeField]
		[Tooltip("Bone id (root-relative path; the root itself is addressed " +
			"by its transform name) of the hips bone, used for proportion " +
			"scaling of the hips translation.")]
		private string _hipsBoneId;

		private SkeletonModel _model;

		/// <summary>
		/// The rig root the skeleton is built from. Never <c>null</c> on a
		/// live component: falls back to this GameObject's transform when
		/// the serialized field is unassigned.
		/// </summary>
		public Transform RootTransform
		{
			get => _root != null ? _root : transform;
		}

		/// <summary>The serialized rig root override (may be <c>null</c>).</summary>
		public Transform Root
		{
			get => _root;
			set => _root = value;
		}

		/// <summary>
		/// Bone id of the hips bone (applied to the built
		/// <see cref="SkeletonModel.HipsBoneId"/>; drives the hips rest
		/// height used for translation scaling).
		/// </summary>
		public string HipsBoneId
		{
			get => _hipsBoneId;
			set => _hipsBoneId = value;
		}

		/// <summary>
		/// The model built by the last <see cref="BuildModel"/> call;
		/// <c>null</c> until the first build.
		/// </summary>
		public SkeletonModel Model
		{
			get => _model;
		}

		private void Reset()
		{
			_root = transform;
		}

		/// <summary>
		/// Walks the hierarchy under <see cref="RootTransform"/>, captures
		/// the current local TRS of every transform as the rest pose, and
		/// builds (and caches) the <see cref="SkeletonModel"/>.
		/// </summary>
		/// <remarks>
		/// Non-destructive: transforms are only read. When
		/// <see cref="HipsBoneId"/> is set and resolves on the built model,
		/// it is applied (driving <see cref="SkeletonModel.HipsRestHeight"/>);
		/// an unresolvable id logs a warning and is ignored.
		/// </remarks>
		/// <returns>The built model (also stored in <see cref="Model"/>).</returns>
		public SkeletonModel BuildModel()
		{
			Transform rootTransform = RootTransform;

			HashSet<Transform> skinnedBones = CollectSkinnedBones(rootTransform);

			var definitions = new List<BoneDefinition>();

			Visit(rootTransform, -1, null);

			var model = new SkeletonFactory().Create(
				definitions,
				rootTransform.name);

			if (!string.IsNullOrEmpty(_hipsBoneId))
			{
				if (model.IndexOf(_hipsBoneId) >= 0)
				{
					model.HipsBoneId = _hipsBoneId;
				}
				else
				{
					Debug.LogWarning(
						$"[RetargetSkeletonComponent] Hips bone id " +
						$"'{_hipsBoneId}' does not resolve on the skeleton " +
						$"built from '{rootTransform.name}'; the hips " +
						"binding is left unset.",
						this);
				}
			}

			_model = model;

			return model;

			// Depth-first pre-order emission (matches the factory's
			// topological order); ids are root-relative paths, the root
			// carrying its own name.
			void Visit(Transform bone, int parentIndex, string pathFromRoot)
			{
				int index = definitions.Count;

				definitions.Add(
					new BoneDefinition
					{
						Id = parentIndex < 0 ? bone.name : pathFromRoot,
						Name = bone.name,
						ParentIndex = parentIndex,
						RestLocalPosition = bone.localPosition.ToNumerics(),
						RestLocalRotation = bone.localRotation.ToNumerics(),
						RestLocalScale = bone.localScale.ToNumerics(),
						Role = skinnedBones.Contains(bone)
							? BoneRole.Deforming
							: BoneRole.Locator,
						RetargetEnabled = true
					});

				for (int i = 0; i < bone.childCount; i++)
				{
					Transform child = bone.GetChild(i);

					Visit(
						child,
						index,
						parentIndex < 0
							? child.name
							: pathFromRoot + "/" + child.name);
				}
			}
		}

		/// <summary>
		/// Reads the hierarchy's current local TRS into a fresh
		/// <see cref="PoseState"/> of the cached model (building the model
		/// first when none was built yet).
		/// </summary>
		/// <returns>The captured pose (world caches already evaluated).</returns>
		/// <exception cref="InvalidOperationException">
		/// A bone id of the model no longer resolves under the root (the
		/// hierarchy changed since the build — rebuild the model).
		/// </exception>
		public PoseState CapturePose()
		{
			SkeletonModel model = _model != null ? _model : BuildModel();

			var pose = new PoseState(model);

			BoneDefinition[] bones = model.Bones;

			for (int i = 0; i < bones.Length; i++)
			{
				Transform bone = ResolveBoneTransform(bones[i].Id);

				pose.Local[i] = new BonePose
				{
					LocalPosition = bone.localPosition.ToNumerics(),
					LocalRotation = bone.localRotation.ToNumerics(),
					LocalScale = bone.localScale.ToNumerics()
				};
			}

			pose.EvaluateWorld();

			return pose;
		}

		/// <summary>
		/// Writes <paramref name="pose"/>'s local TRS onto the hierarchy —
		/// every bone of the pose's skeleton, the root included.
		/// </summary>
		/// <remarks>
		/// Resolution goes through <see cref="ResolveBoneTransform"/>, so a
		/// pose of any structurally identical model applies — the pose's
		/// skeleton instance does not have to be this component's cached
		/// <see cref="Model"/>.
		/// </remarks>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="pose"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// A bone id of the pose's skeleton does not resolve under the
		/// root.
		/// </exception>
		public void ApplyPose(PoseState pose)
		{
			if (pose == null)
			{
				throw new ArgumentNullException(nameof(pose));
			}

			BoneDefinition[] bones = pose.Skeleton.Bones;

			for (int i = 0; i < bones.Length; i++)
			{
				Transform bone = ResolveBoneTransform(bones[i].Id);

				BonePose local = pose.Local[i];

				bone.localPosition = local.LocalPosition.ToUnity();
				bone.localRotation = local.LocalRotation.ToUnity();
				bone.localScale = local.LocalScale.ToUnity();
			}
		}

		/// <summary>
		/// Resolves a bone id to the transform under
		/// <see cref="RootTransform"/>: the root bone's id (the root
		/// transform's name) resolves to the root itself, every other id is
		/// a root-relative path resolved via <see cref="Transform.Find"/>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// <paramref name="boneId"/> is <c>null</c> or empty.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// The id does not resolve to a transform under the root.
		/// </exception>
		public Transform ResolveBoneTransform(string boneId)
		{
			if (string.IsNullOrEmpty(boneId))
			{
				throw new ArgumentException(
					"Bone id must be a non-empty root-relative path (the " +
					"root bone carries the root transform's name).",
					nameof(boneId));
			}

			Transform rootTransform = RootTransform;

			Transform bone = boneId == rootTransform.name
				? rootTransform
				: rootTransform.Find(boneId);

			if (bone == null)
			{
				throw new InvalidOperationException(
					$"Bone id '{boneId}' does not resolve to a transform " +
					$"under rig root '{rootTransform.name}' — the hierarchy " +
					"changed since the model was built; rebuild it.");
			}

			return bone;
		}

		private void OnDrawGizmosSelected()
		{
			Transform rootTransform = RootTransform;

			HashSet<Transform> skinnedBones = CollectSkinnedBones(rootTransform);

			Color previousColor = Gizmos.color;

			WalkBones(
				rootTransform,
				joint =>
				{
					Gizmos.color = RoleColor(RoleOf(joint, skinnedBones));

					Gizmos.DrawSphere(joint.position, 0.02f);
				},
				(parent, child) =>
				{
					Gizmos.color = RoleColor(RoleOf(child, skinnedBones));

					Gizmos.DrawLine(parent.position, child.position);
				});

			Gizmos.color = previousColor;
		}

		/// <summary>
		/// Depth-first walk over the hierarchy under <paramref name="root"/>:
		/// <paramref name="onJoint"/> fires for every transform (the root
		/// included), <paramref name="onSegment"/> for every parent→child
		/// pair. Shared by the gizmo drawing and the scene overlay (and by
		/// tests, which cannot enter a gizmo context — the engine restricts
		/// <c>Gizmos.*</c> calls to the actual gizmo messages).
		/// </summary>
		public static void WalkBones(
			Transform root,
			Action<Transform> onJoint,
			Action<Transform, Transform> onSegment)
		{
			if (root == null)
			{
				return;
			}

			onJoint?.Invoke(root);

			WalkRecursive(root);

			void WalkRecursive(Transform bone)
			{
				for (int i = 0; i < bone.childCount; i++)
				{
					Transform child = bone.GetChild(i);

					onSegment?.Invoke(bone, child);

					onJoint?.Invoke(child);

					WalkRecursive(child);
				}
			}
		}

		private static BoneRole RoleOf(
			Transform bone,
			HashSet<Transform> skinnedBones)
		{
			return skinnedBones.Contains(bone)
				? BoneRole.Deforming
				: BoneRole.Locator;
		}

		private static Color RoleColor(BoneRole role)
		{
			switch (role)
			{
				case BoneRole.Deforming:
					return Color.green;

				case BoneRole.IkTarget:
					return Color.magenta;

				case BoneRole.Helper:
					return Color.yellow;

				default:
					return Color.cyan;
			}
		}

		private static HashSet<Transform> CollectSkinnedBones(Transform root)
		{
			var result = new HashSet<Transform>();

			foreach (SkinnedMeshRenderer renderer in
				root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				Transform[] bones = renderer.bones;

				if (bones == null)
				{
					continue;
				}

				foreach (Transform bone in bones)
				{
					if (bone != null)
					{
						result.Add(bone);
					}
				}
			}

			return result;
		}
	}
}
