using System;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	public static class PrimitiveGenerators
	{
		#region Box

		public static MeshData Box(
			Vector3 extents,
			int subdivX = 1,
			int subdivY = 1,
			int subdivZ = 1)
		{
			var b = new MeshBuilder();

			Vector3 half = extents * 0.5f;

			// Six faces, each a subdivided quad.
			// +X, -X, +Y, -Y, +Z, -Z.
			BuildBoxFace(b, half, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, subdivY, subdivZ);
			BuildBoxFace(b, half, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ, subdivY, subdivZ);
			BuildBoxFace(b, half, Vector3.UnitY, -Vector3.UnitX, Vector3.UnitZ, subdivX, subdivZ);
			BuildBoxFace(b, half, -Vector3.UnitY, -Vector3.UnitX, -Vector3.UnitZ, subdivX, subdivZ);
			BuildBoxFace(b, half, Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, subdivX, subdivY);
			BuildBoxFace(b, half, -Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitY, subdivX, subdivY);

			var mesh = b.Build();

			MeshDataOps.RecalculateNormals(mesh);

			return mesh;
		}

		private static void BuildBoxFace(
			MeshBuilder b,
			Vector3 half,
			Vector3 normal,
			Vector3 uAxis,
			Vector3 vAxis,
			int subdivU,
			int subdivV)
		{
			subdivU = System.Math.Max(1, subdivU);
			subdivV = System.Math.Max(1, subdivV);

			// Face center sits at normal · half-extent along the normal axis.
			Vector3 faceCenter = normal * new Vector3(
				System.Math.Abs(normal.X) * half.X,
				System.Math.Abs(normal.Y) * half.Y,
				System.Math.Abs(normal.Z) * half.Z).Length();

			// Recompute as componentwise: the face offset is half along the
			// normal axis only.
			float offset =
				System.Math.Abs(normal.X) > 0.5f ? half.X :
				System.Math.Abs(normal.Y) > 0.5f ? half.Y :
				half.Z;

			faceCenter = normal * offset;

			// uAxis/vAxis extents: pick the half-extent matching each axis.
			float uExtent =
				System.Math.Abs(uAxis.X) > 0.5f ? half.X :
				System.Math.Abs(uAxis.Y) > 0.5f ? half.Y :
				half.Z;

			float vExtent =
				System.Math.Abs(vAxis.X) > 0.5f ? half.X :
				System.Math.Abs(vAxis.Y) > 0.5f ? half.Y :
				half.Z;

			int baseIndex = b.VertexCount;

			for (int v = 0; v <= subdivV; v++)
			{
				for (int u = 0; u <= subdivU; u++)
				{
					float fu = u / (float)subdivU - 0.5f;
					float fv = v / (float)subdivV - 0.5f;

					Vector3 pos = faceCenter
						+ uAxis * (fu * 2f * uExtent)
						+ vAxis * (fv * 2f * vExtent);

					b.AddVertex(pos, uv: new Vector2(u / (float)subdivU, v / (float)subdivV));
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

					b.AddQuad(i0, i1, i3, i2); // CCW viewed from outside (+normal)
				}
			}
		}

		#endregion

		#region Plane / Grid / Quad (2D, XZ ground)

		public static MeshData Plane(
			float width = 1f,
			float depth = 1f,
			int subdivX = 1,
			int subdivZ = 1)
		{
			var b = new MeshBuilder();

			subdivX = System.Math.Max(1, subdivX);
			subdivZ = System.Math.Max(1, subdivZ);

			for (int z = 0; z <= subdivZ; z++)
			{
				for (int x = 0; x <= subdivX; x++)
				{
					float fx = x / (float)subdivX - 0.5f;
					float fz = z / (float)subdivZ - 0.5f;

					b.AddVertex(
						new Vector3(fx * width, 0f, fz * depth),
						normal: Vector3.UnitY,
						uv: new Vector2(x / (float)subdivX, z / (float)subdivZ));
				}
			}

			for (int z = 0; z < subdivZ; z++)
			{
				for (int x = 0; x < subdivX; x++)
				{
					int i0 = z * (subdivX + 1) + x;
					int i1 = i0 + 1;
					int i2 = i0 + subdivX + 1;
					int i3 = i2 + 1;

					b.AddQuad(i0, i2, i3, i1); // CCW viewed from +Y
				}
			}

			return b.Build();
		}

		public static MeshData Quad(float width = 1f, float height = 1f)
		{
			// XY plane, +Z normal.
			var b = new MeshBuilder();

			float hw = width / 2f;
			float hh = height / 2f;

			int i0 = b.AddVertex(new Vector3(-hw, -hh, 0), Vector3.UnitZ, new Vector2(0, 0));
			int i1 = b.AddVertex(new Vector3(hw, -hh, 0), Vector3.UnitZ, new Vector2(1, 0));
			int i2 = b.AddVertex(new Vector3(hw, hh, 0), Vector3.UnitZ, new Vector2(1, 1));
			int i3 = b.AddVertex(new Vector3(-hw, hh, 0), Vector3.UnitZ, new Vector2(0, 1));

			b.AddQuad(i0, i1, i2, i3);

			return b.Build();
		}

		#endregion

		#region Disc / Ring / RegularPolygon (2D, XY)

		public static MeshData Disc(float radius = 0.5f, int segments = 32)
		{
			var b = new MeshBuilder();

			int center = b.AddVertex(Vector3.Zero, Vector3.UnitZ, new Vector2(0.5f, 0.5f));

			for (int i = 0; i <= segments; i++)
			{
				float a = i / (float)segments * MathF.PI * 2f;

				var pos = new Vector3(
					MathF.Cos(a) * radius,
					MathF.Sin(a) * radius,
					0f);

				b.AddVertex(pos, Vector3.UnitZ,
					new Vector2(
						0.5f + MathF.Cos(a) * 0.5f,
						0.5f + MathF.Sin(a) * 0.5f));
			}

			for (int i = 0; i < segments; i++)
			{
				b.AddTriangle(center, 1 + i, 1 + i + 1);
			}

			return b.Build();
		}

		public static MeshData Ring(float innerRadius = 0.25f, float outerRadius = 0.5f, int segments = 32)
		{
			var b = new MeshBuilder();

			for (int i = 0; i <= segments; i++)
			{
				float a = i / (float)segments * MathF.PI * 2f;
				float ca = MathF.Cos(a);
				float sa = MathF.Sin(a);

				b.AddVertex(new Vector3(ca * innerRadius, sa * innerRadius, 0),
					Vector3.UnitZ, new Vector2(0.5f + ca * 0.25f, 0.5f + sa * 0.25f));

				b.AddVertex(new Vector3(ca * outerRadius, sa * outerRadius, 0),
					Vector3.UnitZ, new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
			}

			for (int i = 0; i < segments; i++)
			{
				int i0 = i * 2;
				int i1 = i0 + 1;
				int i2 = i0 + 2;
				int i3 = i0 + 3;

				b.AddQuad(i0, i2, i3, i1);
			}

			return b.Build();
		}

		public static MeshData RegularPolygon(int sides = 6, float radius = 0.5f)
		{
			return Disc(radius, System.Math.Max(3, sides));
		}

		#endregion
	}
}
