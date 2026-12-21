using System;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	public static class PrimitiveGeneratorsExtended
	{
		#region RoundedBox

		/// <summary>
		/// Box with rounded edges, built as a subdivided cube-projected
		/// rounded cube: each face is a grid whose verts are pushed inward
		/// toward the box, then re-expanded to the rounded shape.
		/// </summary>
		public static MeshData RoundedBox(
			Vector3 extents,
			float cornerRadius,
			int cornerSegments = 4)
		{
			cornerRadius = System.Math.Clamp(
				cornerRadius,
				0f,
				System.Math.Min(extents.X, System.Math.Min(extents.Y, extents.Z)) * 0.5f);

			cornerSegments = System.Math.Max(1, cornerSegments);

			Vector3 half = extents * 0.5f;

			Vector3 inner = half - new Vector3(cornerRadius);

			var b = new MeshBuilder();

			// For each face of the inner box, build a grid, then push each
			// vertex out by the corner radius along the direction from the
			// nearest inner-box point.
			BuildRoundedBoxFace(b, half, inner, cornerRadius, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, cornerSegments);
			BuildRoundedBoxFace(b, half, inner, cornerRadius, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ, cornerSegments);
			BuildRoundedBoxFace(b, half, inner, cornerRadius, Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ, cornerSegments);
			BuildRoundedBoxFace(b, half, inner, cornerRadius, -Vector3.UnitY, -Vector3.UnitX, -Vector3.UnitZ, cornerSegments);
			BuildRoundedBoxFace(b, half, inner, cornerRadius, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, cornerSegments);
			BuildRoundedBoxFace(b, half, inner, cornerRadius, -Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY, cornerSegments);

			var mesh = b.Build();

			MeshDataOps.RecalculateNormals(mesh);

			return mesh;
		}

		private static void BuildRoundedBoxFace(
			MeshBuilder b,
			Vector3 half,
			Vector3 inner,
			float radius,
			Vector3 normal,
			Vector3 uAxis,
			Vector3 vAxis,
			int segments)
		{
			// Subdivs per face: cornerSegments on each edge × 2 + 1 center.
			int subdivU = segments * 2 + 1;
			int subdivV = segments * 2 + 1;

			float offset = System.Math.Abs(normal.X) > 0.5f ? half.X
				: System.Math.Abs(normal.Y) > 0.5f ? half.Y
				: half.Z;

			float uExtent = System.Math.Abs(uAxis.X) > 0.5f ? half.X
				: System.Math.Abs(uAxis.Y) > 0.5f ? half.Y
				: half.Z;

			float vExtent = System.Math.Abs(vAxis.X) > 0.5f ? half.X
				: System.Math.Abs(vAxis.Y) > 0.5f ? half.Y
				: half.Z;

			Vector3 faceCenter = normal * offset;

			int baseIndex = b.VertexCount;

			for (int v = 0; v <= subdivV; v++)
			{
				for (int u = 0; u <= subdivU; u++)
				{
					float fu = u / (float)subdivU - 0.5f;
					float fv = v / (float)subdivV - 0.5f;

					Vector3 flat = faceCenter
						+ uAxis * (fu * 2f * uExtent)
						+ vAxis * (fv * 2f * vExtent);

					// Nearest point on the inner box, then push out by radius.
					Vector3 clamped = Vector3.Clamp(flat, -inner, inner);

					Vector3 dir = flat - clamped;

					Vector3 pos = dir.LengthSquared() > 1e-12f
						? clamped + Vector3.Normalize(dir) * radius
						: flat;

					b.AddVertex(pos, uv: new Vector2(
						u / (float)subdivU, v / (float)subdivV));
				}
			}

			for (int v = 0; v < subdivV; v++)
			{
				for (int u = 0; u < subdivU; u++)
				{
					int i0 = baseIndex + v * (subdivU + 1) + u;
					int i1 = i0 + 1;
					int i2 = i0 + subdivU + 1;
					int i3 = i2 + 1;

					b.AddQuad(i0, i1, i3, i2); // CCW from outside
				}
			}
		}

		#endregion

		#region Arrow

		/// <summary>
		/// An arrow: a cylinder shaft + cone head, merged into one mesh.
		/// Points along +Z (from origin to totalLength).
		/// </summary>
		public static MeshData Arrow(
			float shaftRadius = 0.05f,
			float shaftLength = 0.8f,
			float headRadius = 0.12f,
			float headLength = 0.2f,
			int radialSegments = 16,
			bool capped = true)
		{
			var b = new MeshBuilder();

			radialSegments = System.Math.Max(3, radialSegments);

			float half = shaftLength * 0.5f;

			// --- Shaft: cylinder from z=-half to z=half ---
			for (int s = 0; s <= radialSegments; s++)
			{
				float theta = s / (float)radialSegments * MathF.PI * 2f;
				float ca = MathF.Cos(theta);
				float sa = MathF.Sin(theta);

				var normal = new Vector3(ca, sa, 0);

				b.AddVertex(
					new Vector3(ca * shaftRadius, sa * shaftRadius, -half),
					normal,
					new Vector2(s / (float)radialSegments, 0f));
				b.AddVertex(
					new Vector3(ca * shaftRadius, sa * shaftRadius, half),
					normal,
					new Vector2(s / (float)radialSegments, 0.8f));
			}

			for (int s = 0; s < radialSegments; s++)
			{
				int i0 = s * 2;
				int i1 = i0 + 1;
				int i2 = i0 + 2;
				int i3 = i0 + 3;

				b.AddQuad(i0, i1, i3, i2);
			}

			// --- Head: cone from z=half to z=half+headLength ---
			int headBase = b.VertexCount;

			float slope = (headRadius) / headLength; // for the cone normal

			for (int s = 0; s <= radialSegments; s++)
			{
				float theta = s / (float)radialSegments * MathF.PI * 2f;
				float ca = MathF.Cos(theta);
				float sa = MathF.Sin(theta);

				var normal = Vector3.Normalize(
					new Vector3(ca, sa, slope));

				b.AddVertex(
					new Vector3(ca * headRadius, sa * headRadius, half),
					normal,
					new Vector2(s / (float)radialSegments, 0.8f));
				b.AddVertex(
					new Vector3(0f, 0f, half + headLength),
					normal,
					new Vector2(s / (float)radialSegments, 1f));
			}

			for (int s = 0; s < radialSegments; s++)
			{
				int i0 = headBase + s * 2;
				int i1 = i0 + 1;
				int i2 = i0 + 2;
				int i3 = i0 + 3;

				// The apex ring is degenerate (all at the tip) — emit
				// triangles only.
				b.AddTriangle(i0, i1, i2);
			}

			// --- Caps ---
			if (capped)
			{
				// Base cap (z = -half, facing -Z).
				int capCenter = b.AddVertex(
					new Vector3(0f, 0f, -half),
					-Vector3.UnitZ,
					new Vector2(0.5f, 0.5f));

				int capRingBase = b.VertexCount;

				for (int s = 0; s <= radialSegments; s++)
				{
					float theta = s / (float)radialSegments * MathF.PI * 2f;

					b.AddVertex(
						new Vector3(
							MathF.Cos(theta) * shaftRadius,
							MathF.Sin(theta) * shaftRadius,
							-half),
						-Vector3.UnitZ,
						new Vector2(0.5f, 0.5f));
				}

				for (int s = 0; s < radialSegments; s++)
				{
					b.AddTriangle(capCenter, capRingBase + s, capRingBase + s + 1);
				}

				// Shaft-to-head annulus (the flat ring at z=half between the
				// shaft radius and the head base radius), facing -Z.
				int annulusBase = b.VertexCount;

				for (int s = 0; s <= radialSegments; s++)
				{
					float theta = s / (float)radialSegments * MathF.PI * 2f;
					float ca = MathF.Cos(theta);
					float sa = MathF.Sin(theta);

					b.AddVertex(
						new Vector3(ca * shaftRadius, sa * shaftRadius, half),
						-Vector3.UnitZ);
					b.AddVertex(
						new Vector3(ca * headRadius, sa * headRadius, half),
						-Vector3.UnitZ);
				}

				for (int s = 0; s < radialSegments; s++)
				{
					int i0 = annulusBase + s * 2;
					int i1 = i0 + 1;
					int i2 = i0 + 2;
					int i3 = i0 + 3;

					b.AddQuad(i0, i2, i3, i1);
				}
			}

			var mesh = b.Build();

			mesh.InvalidateBounds();

			return mesh;
		}

		#endregion
	}
}
