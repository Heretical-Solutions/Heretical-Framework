using System;
using System.Collections.Generic;

using HereticalSolutions.AnimationRetargeting.Locators;
using HereticalSolutions.AnimationRetargeting.Skeleton;

using HereticalSolutions.Math.Unity;

using UnityEngine;

namespace HereticalSolutions.AnimationRetargeting.Unity
{
	/// <summary>
	/// Scene-side locator (architecture doc §8/§9.1): a named transform
	/// defined relative to a host bone or the world, converted to an
	/// engine-free <see cref="LocatorDefinition"/> via
	/// <see cref="ToDefinition"/>.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The mapping to the definition is pure: the serialized
	/// <see cref="LocalOffset"/> / <see cref="LocalRotationOffset"/> fields
	/// carry over verbatim — bone-attached locators interpret them as the
	/// bone-local rigid offset, static locators (no
	/// <see cref="HostBone"/>) as world-space TRS, and dynamic locators
	/// ignore them (driven externally per frame; this component's own
	/// transform is the natural driver).
	/// </para>
	/// <para>
	/// <see cref="ToDefinition"/> resolves <see cref="HostBone"/> to a bone
	/// id by walking the host's ancestry for the skeleton's root-bone
	/// segment (the root transform's name — the
	/// <see cref="RetargetSkeletonComponent"/> id convention) and taking
	/// the path below it; the result is verified against the skeleton, so
	/// a host that is not part of the rig fails loudly.
	/// </para>
	/// </remarks>
	[AddComponentMenu("Heretical/Animation Retargeting/Locator")]
	public class LocatorComponent : MonoBehaviour
	{
		[SerializeField]
		[Tooltip("Stable locator id. Defaults to the GameObject name when " +
			"empty.")]
		private string _locatorId;

		[SerializeField]
		[Tooltip("Dynamic locators are driven externally per frame (e.g. a " +
			"weapon transform); the pose-driven resolver cannot evaluate " +
			"them from the skeleton.")]
		private bool _isDynamic;

		[SerializeField]
		[Tooltip("Bone-local position offset (bone-attached) or world " +
			"position (static). Unused for dynamic locators.")]
		private Vector3 _localOffset;

		[SerializeField]
		[Tooltip("Bone-local rotation offset in euler degrees " +
			"(bone-attached) or world rotation (static). Unused for " +
			"dynamic locators.")]
		private Vector3 _localRotationEuler;

		[SerializeField]
		[Tooltip("The bone the locator rides; unassigned = world-static " +
			"(or world-driven when dynamic).")]
		private Transform _hostBone;

		/// <summary>
		/// Stable locator id; the GameObject name is used when the
		/// serialized field is empty.
		/// </summary>
		public string LocatorId
		{
			get => string.IsNullOrEmpty(_locatorId) ? name : _locatorId;
			set => _locatorId = value;
		}

		/// <summary>
		/// <c>true</c> = driven externally per frame; <c>false</c> =
		/// evaluated from the skeleton pose (bone-attached) or interpreted
		/// as world TRS (static).
		/// </summary>
		public bool IsDynamic
		{
			get => _isDynamic;
			set => _isDynamic = value;
		}

		/// <summary>
		/// Bone-local position offset (bone-attached) or world position
		/// (static).
		/// </summary>
		public Vector3 LocalOffset
		{
			get => _localOffset;
			set => _localOffset = value;
		}

		/// <summary>
		/// Bone-local rotation offset (bone-attached) or world rotation
		/// (static), serialized as euler degrees.
		/// </summary>
		public Quaternion LocalRotationOffset
		{
			get => Quaternion.Euler(_localRotationEuler);
			set => _localRotationEuler = value.eulerAngles;
		}

		/// <summary>
		/// The bone the locator rides; <c>null</c> = world-static (or
		/// world-driven when dynamic).
		/// </summary>
		public Transform HostBone
		{
			get => _hostBone;
			set => _hostBone = value;
		}

		/// <summary>
		/// Converts this component to an engine-free
		/// <see cref="LocatorDefinition"/>, resolving <see cref="HostBone"/>
		/// to its bone id on <paramref name="ownerSkeleton"/>.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="ownerSkeleton"/> is <c>null</c>.
		/// </exception>
		/// <exception cref="InvalidOperationException">
		/// <see cref="HostBone"/> is set but does not resolve to a bone of
		/// <paramref name="ownerSkeleton"/> (the host is not part of the
		/// rig the skeleton was built from).
		/// </exception>
		public LocatorDefinition ToDefinition(SkeletonModel ownerSkeleton)
		{
			if (ownerSkeleton == null)
			{
				throw new ArgumentNullException(nameof(ownerSkeleton));
			}

			string boneId = _hostBone != null
				? ResolveBoneId(ownerSkeleton, _hostBone)
				: null;

			return new LocatorDefinition
			{
				Id = LocatorId,
				BoneId = boneId,
				LocalOffset = _localOffset.ToNumerics(),
				LocalRotationOffset = LocalRotationOffset.ToNumerics(),
				IsDynamic = _isDynamic
			};
		}

		// Resolves the host transform to its bone id: walks the ancestry to
		// the scene root, finds the LAST segment equal to the skeleton's
		// root bone id (the rig root transform's name), and joins the
		// segments below it into the root-relative path (the root bone
		// itself maps to the root id). Verified against the skeleton.
		private static string ResolveBoneId(
			SkeletonModel skeleton,
			Transform hostBone)
		{
			var segments = new List<string>();

			for (Transform current = hostBone;
				current != null;
				current = current.parent)
			{
				segments.Add(current.name);
			}

			segments.Reverse();

			string rootBoneId = skeleton.RootBoneId;

			int rootSegmentIndex = -1;

			for (int i = segments.Count - 1; i >= 0; i--)
			{
				if (segments[i] == rootBoneId)
				{
					rootSegmentIndex = i;

					break;
				}
			}

			if (rootSegmentIndex < 0)
			{
				throw new InvalidOperationException(
					$"Locator host bone '{hostBone.name}' is not under the " +
					$"rig root '{rootBoneId}' the skeleton was built from.");
			}

			string boneId = rootSegmentIndex == segments.Count - 1
				? rootBoneId
				: string.Join(
					"/",
					segments.GetRange(
						rootSegmentIndex + 1,
						segments.Count - rootSegmentIndex - 1));

			if (skeleton.IndexOf(boneId) < 0)
			{
				throw new InvalidOperationException(
					$"Locator host bone '{hostBone.name}' resolves to bone " +
					$"id '{boneId}', which is not part of skeleton " +
					$"'{rootBoneId}'.");
			}

			return boneId;
		}

		private void OnDrawGizmosSelected()
		{
			Color previousColor = Gizmos.color;

			Gizmos.color = _isDynamic ? Color.magenta : Color.cyan;

			Vector3 position;
			Quaternion rotation;

			if (_hostBone != null)
			{
				// Rigid offset composition (locator offsets ignore bone
				// scale per the LocatorDefinition contract).
				position = _hostBone.position
					+ _hostBone.rotation * _localOffset;

				rotation = _hostBone.rotation * LocalRotationOffset;
			}
			else
			{
				position = transform.position;
				rotation = transform.rotation;
			}

			Gizmos.DrawSphere(position, 0.02f);

			Gizmos.DrawLine(position, position + rotation * Vector3.forward * 0.1f);

			Gizmos.color = previousColor;
		}
	}
}
