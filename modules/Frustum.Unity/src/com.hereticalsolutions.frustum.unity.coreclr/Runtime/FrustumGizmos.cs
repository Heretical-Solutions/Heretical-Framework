using System.Numerics;

namespace HereticalSolutions.Frustum.Unity
{
	/// <summary>
	/// Gizmo drawing helpers for frusta. Call from
	/// <c>MonoBehaviour.OnDrawGizmos</c> / <c>OnDrawGizmosSelected</c>.
	/// All drawing goes through <see cref="UnityEngine.Gizmos"/> and
	/// respects its current color and matrix.
	/// </summary>
	public static class FrustumGizmos
	{
		/// <summary>
		/// Draws the frustum wireframe: near and far rectangles plus the
		/// four side edges. Does nothing for frusta with degenerate corners
		/// (e.g. infinite far plane).
		/// </summary>
		public static void DrawFrustumWire(in Frustum3 frustum)
		{
			Vector3[] corners = new Vector3[Frustum3.CornerCount];

			if (!FrustumOperations.TryGetCorners(in frustum, corners))
			{
				return;
			}

			// Corner order: 0..3 near (LB, RB, RT, LT), 4..7 far (same).
			DrawQuad(corners[0], corners[1], corners[2], corners[3]);
			DrawQuad(corners[4], corners[5], corners[6], corners[7]);

			for (int i = 0; i < 4; i++)
			{
				DrawLine(corners[i], corners[i + 4]);
			}
		}

		/// <summary>
		/// Draws each frustum plane as a quad fitted to the frustum's
		/// bounding box, with a short line indicating the (inward) normal
		/// direction.
		/// </summary>
		/// <param name="frustum">Frustum to draw.</param>
		/// <param name="planeSize">
		/// Side length of each plane quad. When <= 0, a size is derived
		/// from the frustum's bounding box.
		/// </param>
		public static void DrawPlanes(in Frustum3 frustum, float planeSize = 0f)
		{
			if (planeSize <= 0f)
			{
				planeSize = 1f;

				if (FrustumOperations.TryGetBoundingAABB(in frustum, out SpacePartitioning.AABB3 bounds))
				{
					Vector3 size = bounds.Size;

					float maxExtent = size.X;

					if (size.Y > maxExtent) maxExtent = size.Y;
					if (size.Z > maxExtent) maxExtent = size.Z;

					if (maxExtent > 1e-6f)
					{
						planeSize = maxExtent;
					}
				}
			}

			for (int i = 0; i < Frustum3.PlaneCount; i++)
			{
				Plane3 plane = frustum[(EFrustumPlane)i];

				DrawPlane(plane, planeSize);
			}
		}

		/// <summary>
		/// Draws one plane as a quad centered at the origin-projected point,
		/// with a short line along its normal.
		/// </summary>
		public static void DrawPlane(in Plane3 plane, float planeSize)
		{
			Vector3 center = plane.ClosestPoint(Vector3.Zero);

			// Build an orthonormal basis in the plane.
			Vector3 tangent = Vector3.Cross(plane.Normal, Vector3.UnitY);

			if (tangent.LengthSquared() < 1e-6f)
			{
				tangent = Vector3.Cross(plane.Normal, Vector3.UnitX);
			}

			tangent = Vector3.Normalize(tangent);

			Vector3 bitangent = Vector3.Cross(plane.Normal, tangent);

			float half = planeSize * 0.5f;

			Vector3 c0 = center - tangent * half - bitangent * half;
			Vector3 c1 = center + tangent * half - bitangent * half;
			Vector3 c2 = center + tangent * half + bitangent * half;
			Vector3 c3 = center - tangent * half + bitangent * half;

			DrawQuad(c0, c1, c2, c3);

			DrawLine(center, center + plane.Normal * (planeSize * 0.25f));
		}

		/// <summary>
		/// Draws the 8 frustum corners as small crosses. Does nothing for
		/// frusta with degenerate corners.
		/// </summary>
		public static void DrawCorners(in Frustum3 frustum, float markerSize = 0.1f)
		{
			Vector3[] corners = new Vector3[Frustum3.CornerCount];

			if (!FrustumOperations.TryGetCorners(in frustum, corners))
			{
				return;
			}

			float half = markerSize * 0.5f;

			for (int i = 0; i < corners.Length; i++)
			{
				Vector3 c = corners[i];

				DrawLine(c - new Vector3(half, 0f, 0f), c + new Vector3(half, 0f, 0f));
				DrawLine(c - new Vector3(0f, half, 0f), c + new Vector3(0f, half, 0f));
				DrawLine(c - new Vector3(0f, 0f, half), c + new Vector3(0f, 0f, half));
			}
		}

		/// <summary>
		/// Draws the frustum wireframe plus the near/far rectangles of each
		/// depth-split child, visualizing cascade splits.
		/// </summary>
		/// <param name="frustum">Parent frustum.</param>
		/// <param name="scheme">Split ratio scheme.</param>
		/// <param name="blend">Blend weight for the blended scheme.</param>
		/// <param name="splitCount">Number of sub-frusta.</param>
		public static void DrawDepthSplits(
			in Frustum3 frustum,
			EDepthSplitScheme scheme,
			float blend,
			int splitCount)
		{
			if (splitCount < 1)
			{
				splitCount = 1;
			}

			Frustum3[] children = new Frustum3[splitCount];

			if (!FrustumOperations.TrySplitByDepth(
				in frustum,
				scheme,
				blend,
				splitCount,
				children))
			{
				return;
			}

			DrawFrustumWire(in frustum);

			for (int i = 0; i < children.Length; i++)
			{
				Vector3[] corners = new Vector3[Frustum3.CornerCount];

				if (!FrustumOperations.TryGetCorners(in children[i], corners))
				{
					continue;
				}

				// Draw the child's near rectangle; the last child's far
				// rectangle coincides with the parent's, already drawn.
				DrawQuad(corners[0], corners[1], corners[2], corners[3]);
			}
		}

		private static void DrawQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			DrawLine(a, b);
			DrawLine(b, c);
			DrawLine(c, d);
			DrawLine(d, a);
		}

		private static void DrawLine(Vector3 from, Vector3 to)
		{
			UnityEngine.Gizmos.DrawLine(
				FrustumUnityConversions.ToUnityVector(from),
				FrustumUnityConversions.ToUnityVector(to));
		}
	}
}
