using HereticalSolutions.Frustum;

using UnityEngine;

namespace HereticalSolutions.Culling.Unity
{
	/// <summary>
	/// Gizmo debug drawing for cull results (editor only). Cull-result
	/// coloring: green = <see cref="ECullClassification.Visible"/>, yellow =
	/// <see cref="ECullClassification.Intersecting"/>, red =
	/// <see cref="ECullClassification.Culled"/>. All drawing happens with
	/// the caller's gizmo context; only <see cref="Gizmos.color"/> is
	/// touched and restored.
	/// </summary>
	public static class CullingGizmos
	{
		/// <summary>Gizmo color for fully-visible items.</summary>
		public static readonly Color VisibleColor = new Color(0.2f, 0.9f, 0.2f, 1f);

		/// <summary>Gizmo color for partially-visible (intersecting) items.</summary>
		public static readonly Color IntersectingColor = new Color(0.95f, 0.85f, 0.1f, 1f);

		/// <summary>Gizmo color for culled items.</summary>
		public static readonly Color CulledColor = new Color(0.9f, 0.2f, 0.2f, 1f);

		/// <summary>
		/// Maps a classification to its gizmo color.
		/// </summary>
		public static Color ColorFor(ECullClassification classification)
		{
			switch (classification)
			{
				case ECullClassification.Visible:
					return VisibleColor;

				case ECullClassification.Intersecting:
					return IntersectingColor;

				default:
					return CulledColor;
			}
		}

		/// <summary>
		/// Draws one item's bounds as a wire cube in the color of its
		/// classification.
		/// </summary>
		public static void DrawItem(
			ICullable item,
			ECullClassification classification)
		{
			Color previousColor = Gizmos.color;

			Gizmos.color = ColorFor(classification);

			var bounds = item.Bounds;

			Gizmos.DrawWireCube(
				ToUnity(bounds.Center),
				ToUnity(bounds.Size));

			Gizmos.color = previousColor;
		}

		/// <summary>
		/// Draws the last-computed delta state of every member of a group
		/// for one view: visible members in <see cref="VisibleColor"/>,
		/// hidden members in <see cref="CulledColor"/>.
		/// </summary>
		public static void DrawGroupDeltas(CullingGroup group, int viewId)
		{
			Color previousColor = Gizmos.color;

			System.Collections.Generic.IReadOnlyList<ICullable> members = group.Items;

			for (int i = 0; i < members.Count; i++)
			{
				ICullable item = members[i];

				Gizmos.color = group.IsVisible(item, viewId)
					? VisibleColor
					: CulledColor;

				var bounds = item.Bounds;

				Gizmos.DrawWireCube(
					ToUnity(bounds.Center),
					ToUnity(bounds.Size));
			}

			Gizmos.color = previousColor;
		}

		/// <summary>
		/// Draws a frustum's edges (near/far rectangles and connecting
		/// lines) in the current gizmo color.
		/// </summary>
		public static void DrawFrustum(in Frustum3 frustum)
		{
			// Frustum corners are System.Numerics; DrawEdge takes UnityEngine
			// (implicit conversion). Fully qualify to avoid the using-directive
			// ambiguity resolving to UnityEngine.Vector3[].
			var corners = new System.Numerics.Vector3[Frustum3.CornerCount];

			if (!FrustumOperations.TryGetCorners(in frustum, corners))
			{
				return;
			}

			// Near rectangle.
			DrawEdge(corners[0], corners[1]);
			DrawEdge(corners[1], corners[2]);
			DrawEdge(corners[2], corners[3]);
			DrawEdge(corners[3], corners[0]);

			// Far rectangle.
			DrawEdge(corners[4], corners[5]);
			DrawEdge(corners[5], corners[6]);
			DrawEdge(corners[6], corners[7]);
			DrawEdge(corners[7], corners[4]);

			// Near-to-far edges.
			DrawEdge(corners[0], corners[4]);
			DrawEdge(corners[1], corners[5]);
			DrawEdge(corners[2], corners[6]);
			DrawEdge(corners[3], corners[7]);
		}

		private static void DrawEdge(System.Numerics.Vector3 a, System.Numerics.Vector3 b)
		{
			Gizmos.DrawLine(ToUnity(a), ToUnity(b));
		}

		private static Vector3 ToUnity(System.Numerics.Vector3 v)
		{
			return new Vector3(v.X, v.Y, v.Z);
		}
	}
}
