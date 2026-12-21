using System.Numerics;

namespace HereticalSolutions.AnimationRetargeting.Skeleton
{
	/// <summary>
	/// Build-time description of one skeleton bone.
	/// </summary>
	/// <remarks>
	/// Bones are identified by stable string ids (by default: transform path
	/// on Unity import; name when unambiguous). Parentage is expressed as an
	/// index into the defining bone list — no reference cycles, DTO-friendly.
	/// The <c>SkeletonFactory</c> topologically re-sorts the bones
	/// (parents before children) and remaps <see cref="ParentIndex"/> into
	/// the sorted order, so the input order itself is not constrained beyond
	/// forming a single rooted tree.
	/// </remarks>
	public sealed class BoneDefinition
	{
		/// <summary>Stable identifier (path-based by default).</summary>
		public string Id;

		/// <summary>Display name / mapping source.</summary>
		public string Name;

		/// <summary>
		/// Index of the parent bone inside the defining list;
		/// <c>-1</c> for the root.
		/// </summary>
		public int ParentIndex;

		/// <summary>Rest-pose local position.</summary>
		public Vector3 RestLocalPosition;

		/// <summary>Rest-pose local rotation.</summary>
		public Quaternion RestLocalRotation;

		/// <summary>Rest-pose local scale.</summary>
		public Vector3 RestLocalScale;

		/// <summary>Semantic role of the bone.</summary>
		public BoneRole Role;

		/// <summary>Per-bone retargeting kill switch.</summary>
		public bool RetargetEnabled;
	}
}
