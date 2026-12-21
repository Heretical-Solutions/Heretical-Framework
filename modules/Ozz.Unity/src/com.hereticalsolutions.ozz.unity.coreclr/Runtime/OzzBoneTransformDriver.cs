using System.Collections.Generic;
using UnityEngine;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Drives a hierarchy of child <c>Transform</c>s from the player's
	/// model-space matrices. On <see cref="Awake"/> it walks the skeleton joint
	/// names and matches them to named children (case-sensitive). Per frame
	/// it decomposes each model matrix and writes TRS to the matched child.
	///
	/// Use this when the skeleton is expressed as Unity <c>Transform</c>s
	/// (no skinned mesh). For GPU skinning use <c>OzzSkinnedMeshComponent</c>
	/// instead (planned).
	/// </summary>
	[DisallowMultipleComponent]
	public class OzzBoneTransformDriver : MonoBehaviour
	{
		[SerializeField] private OzzSkeletonAsset skeleton;
		[SerializeField] private Transform root;
		[SerializeField] private bool matchByIndexIfNameFails = true;

		private Transform[] jointTransforms;
		private bool initialized;

		/// <summary>Builds the joint-index → <c>Transform</c> map by matching
		/// skeleton joint names to descendant <c>Transform</c> names.</summary>
		public void Initialize(OzzSkeletonAsset skeletonAsset, Transform rootTransform)
		{
			skeleton = skeletonAsset;
			root = rootTransform;
			BuildMap();
		}

		private void Awake()
		{
			if (skeleton == null) skeleton = GetComponentInParent<OzzAnimatorComponent>()?.Skeleton;
			if (root == null) root = transform;
			if (skeleton != null) BuildMap();
		}

		private void BuildMap()
		{
			if (skeleton == null || root == null) { initialized = false; return; }
			int n = skeleton.NumJoints;
			jointTransforms = new Transform[n];
			var named = new Dictionary<string, Transform>(n);
			CollectNamedTransforms(root, named);
			for (int i = 0; i < n; i++)
			{
				string jn = skeleton.JointName(i);
				if (jn != null && named.TryGetValue(jn, out var t))
				{
					jointTransforms[i] = t;
					continue;
				}
				if (matchByIndexIfNameFails)
				{
					// Fall back to the i-th child in depth order.
					Transform idx = FindByIndex(root, i);
					jointTransforms[i] = idx;
				}
			}
			initialized = true;
		}

		private static void CollectNamedTransforms(Transform t, Dictionary<string, Transform> dst)
		{
			if (t == null) return;
			if (!dst.ContainsKey(t.name)) dst[t.name] = t;
			for (int i = 0; i < t.childCount; i++)
				CollectNamedTransforms(t.GetChild(i), dst);
		}

		private static Transform FindByIndex(Transform t, int index)
		{
			if (t == null) return null;
			if (index == 0) return t;
			int consumed = 1;
			for (int i = 0; i < t.childCount; i++)
			{
				var child = t.GetChild(i);
				int subtree = CountSubtree(child);
				if (index - consumed <= subtree)
					return FindByIndex(child, index - consumed);
				consumed += subtree + 1;
			}
			return null;
		}

		private static int CountSubtree(Transform t)
		{
			if (t == null) return 0;
			int c = 1;
			for (int i = 0; i < t.childCount; i++) c += CountSubtree(t.GetChild(i));
			return c;
		}

		/// <summary>Applies the player's flat model-space matrices to the
		/// matched child <c>Transform</c>s. Call after
		/// <see cref="OzzAnimationPlayer.Update"/>. <paramref name="modelsFlat"/>
		/// is the column-major flat buffer (16 floats per joint, length =
		/// NumJoints*16), as exposed by <see cref="OzzBuffers.ModelsFlat"/>.</summary>
		public void ApplyModels(float[] modelsFlat, int numJoints)
		{
			if (!initialized || modelsFlat == null) return;
			Matrix4x4 m = Matrix4x4.identity;
			for (int i = 0; i < numJoints && i < jointTransforms.Length; i++)
			{
				var t = jointTransforms[i];
				if (t == null) continue;
				int b = i * 16;
				for (int c = 0; c < 4; c++)
					for (int r = 0; r < 4; r++)
						m[r, c] = modelsFlat[b + c * 4 + r];
				// Decompose into world TRS. This sets local-to-world directly,
				// which is correct for model-space matrices whose root is the
				// driver's transform.
				t.position = m.GetPosition();
				t.rotation = m.rotation;
				t.localScale = m.lossyScale;
			}
		}
	}
}
