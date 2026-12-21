using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

using HereticalSolutions.AnimationRetargeting.Skeleton;

namespace HereticalSolutions.AnimationRetargeting.Mapping
{
	/// <summary>
	/// Persistent (DTO-serializable) source→target bone mapping profile.
	/// </summary>
	/// <remarks>
	/// Holds one <see cref="BoneMappingEntry"/> per source bone (unmapped
	/// entries carry a <c>null</c> target id), the root motion settings, the
	/// hips translation scale, the multi-bone chain fills, and the per-bone
	/// alignment rotations estimated during calibration (<c>PoseRetargeter</c> consumes
	/// them; unset dictionaries stay empty).
	/// </remarks>
	public sealed class BoneMappingProfile
	{
		/// <summary>Display name of the profile.</summary>
		public string Name;

		/// <summary>
		/// Bone-name set hash of the source skeleton (see
		/// <see cref="ComputeFingerprint"/>), for auto-suggestion.
		/// </summary>
		public string SourceSkeletonFingerprint;

		/// <summary>
		/// Bone-name set hash of the target skeleton (see
		/// <see cref="ComputeFingerprint"/>), for auto-suggestion.
		/// </summary>
		public string TargetSkeletonFingerprint;

		/// <summary>One mapping entry per source bone.</summary>
		public BoneMappingEntry[] Entries = new BoneMappingEntry[0];

		/// <summary>Root motion handling settings.</summary>
		public RootMotionSettings RootMotion = new RootMotionSettings();

		/// <summary>
		/// Hips translation scale; the automatic value is
		/// target/source hips rest height.
		/// </summary>
		public float HipTranslationScale = 1f;

		/// <summary>
		/// When <c>true</c>, <see cref="HipTranslationScale"/> is a manual
		/// override and the auto ratio is not applied.
		/// </summary>
		public bool OverrideHipScale;

		/// <summary>Multi-bone chain fills (neck fill, arms, legs).</summary>
		public ChainMapping[] ChainMappings = new ChainMapping[0];

		/// <summary>
		/// Per-source-bone rest-local alignment rotations, keyed by bone id.
		/// Filled by calibration; consumed by the delta transfer.
		/// </summary>
		public Dictionary<string, Quaternion> SourceAlignmentRotations =
			new Dictionary<string, Quaternion>();

		/// <summary>
		/// Per-target-bone rest-local alignment rotations, keyed by bone id.
		/// Filled by calibration; consumed by the delta transfer.
		/// </summary>
		public Dictionary<string, Quaternion> TargetAlignmentRotations =
			new Dictionary<string, Quaternion>();

		/// <summary>
		/// Computes a stable fingerprint of a skeleton from its bone-name
		/// set, usable for rig-family auto-suggestion of profiles.
		/// </summary>
		/// <remarks>
		/// Deterministic: bone names (falling back to the bone id when the
		/// name is missing) are lowercased (invariant culture), deduplicated,
		/// ordinal-sorted, and hashed with 64-bit FNV-1a over their UTF-8
		/// bytes (a 0xFF separator byte is folded between entries); the
		/// result is the 16-character lowercase hex digest. The fingerprint
		/// is invariant to bone order and to duplicate display names.
		/// </remarks>
		/// <param name="skeleton">The skeleton to fingerprint.</param>
		/// <returns>The 16-character hex fingerprint.</returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="skeleton"/> is <c>null</c>.
		/// </exception>
		public static string ComputeFingerprint(SkeletonModel skeleton)
		{
			if (skeleton == null)
			{
				throw new ArgumentNullException(nameof(skeleton));
			}

			var names = new HashSet<string>(StringComparer.Ordinal);

			foreach (BoneDefinition bone in skeleton.Bones)
			{
				string name = bone.Name ?? bone.Id;

				if (string.IsNullOrEmpty(name))
				{
					continue;
				}

				names.Add(name.ToLowerInvariant());
			}

			var sorted = new List<string>(names);

			sorted.Sort(StringComparer.Ordinal);

			// 64-bit FNV-1a (https://en.wikipedia.org/wiki/Fowler–Noll–Vo_hash_function):
			// hash = offset basis; per byte: hash ^= b; hash *= prime (mod 2^64).
			const ulong offsetBasis = 14695981039346656037UL;
			const ulong prime = 1099511628211UL;

			ulong hash = offsetBasis;

			foreach (string name in sorted)
			{
				byte[] bytes = Encoding.UTF8.GetBytes(name);

				foreach (byte b in bytes)
				{
					hash ^= b;
					hash *= prime;
				}

				hash ^= 0xFF;
				hash *= prime;
			}

			return hash.ToString("x16");
		}
	}
}
