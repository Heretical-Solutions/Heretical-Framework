using System;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Profile extrusion (along +Z) and lathe (revolve around +Y).
	/// </summary>
	public static class ProfileGenerators
	{
		#region Extrude

		public static MeshData Extrude(
			IProfile2D profile,
			float depth,
			bool capStart = true,
			bool capEnd = true)
		{
			var outline = profile.Outline;

			var b = new MeshBuilder();

			float half = depth / 2f;

			// Front ring (z = -half), back ring (z = +half).
			foreach (var p in outline)
			{
				b.AddVertex(new Vector3(p.X, p.Y, -half),
					uv: new Vector2(p.X, p.Y));
			}

			foreach (var p in outline)
			{
				b.AddVertex(new Vector3(p.X, p.Y, half),
					uv: new Vector2(p.X, p.Y));
			}

			int n = outline.Count;

			// Side walls.
			for (int i = 0; i < n; i++)
			{
				int next = (i + 1) % n;

				int f0 = i;
				int f1 = next;
				int b0 = n + i;
				int b1 = n + next;

				b.AddQuad(f0, b0, b1, f1);
			}

			var mesh = b.Build();

			// Fan caps (convex profiles).
			if (capStart)
			{
				AddFanCap(mesh, outline, -half, true);
			}

			if (capEnd)
			{
				AddFanCap(mesh, outline, half, false);
			}

			MeshDataOps.RecalculateNormals(mesh);

			return mesh;
		}

		#endregion

		#region Lathe

		public static MeshData Lathe(
			IProfile2D profile,
			int segments = 32,
			float angleRange = 360f)
		{
			var outline = profile.Outline;

			var b = new MeshBuilder();

			float rangeRad = angleRange * MathF.PI / 180f;

			// profile X = radius from axis, Y = height along axis.
			for (int s = 0; s <= segments; s++)
			{
				float theta = s / (float)segments * rangeRad;
				float ca = MathF.Cos(theta);
				float sa = MathF.Sin(theta);

				for (int i = 0; i < outline.Count; i++)
				{
					float r = outline[i].X;
					float y = outline[i].Y;

					var pos = new Vector3(ca * r, y, sa * r);

					// Approximate normal from outline tangent.
					Vector3 normal;

					if (i < outline.Count - 1)
					{
						Vector2 tangent2 = outline[i + 1] - outline[i];

						if (tangent2.LengthSquared() > 1e-10f)
						{
							tangent2 = Vector2.Normalize(tangent2);
							Vector2 normal2 = new Vector2(-tangent2.Y, tangent2.X);
							normal = Vector3.Normalize(
								new Vector3(ca * normal2.X, normal2.Y, sa * normal2.X));
						}
						else
						{
							normal = new Vector3(ca, 0, sa);
						}
					}
					else
					{
						normal = new Vector3(ca, 0, sa);
					}

					b.AddVertex(pos, normal,
						new Vector2(s / (float)segments, i / (float)(outline.Count - 1)));
				}
			}

			int profileSize = outline.Count;

			for (int s = 0; s < segments; s++)
			{
				for (int i = 0; i < profileSize - 1; i++)
				{
					int i0 = s * profileSize + i;
					int i1 = i0 + 1;
					int i2 = i0 + profileSize;
					int i3 = i2 + 1;

					b.AddQuad(i0, i2, i3, i1);
				}
			}

			return b.Build();
		}

		#endregion

		private static void AddFanCap(
			MeshData mesh,
			System.Collections.Generic.IReadOnlyList<Vector2> outline,
			float z,
			bool isStart)
		{
			int oldVertCount = mesh.VertexCount;

			var newVerts = new Vector3[oldVertCount + 1];
			Array.Copy(mesh.Vertices, newVerts, oldVertCount);

			var newNormals = new Vector3[oldVertCount + 1];
			if (mesh.Normals != null) Array.Copy(mesh.Normals, newNormals, oldVertCount);

			var newUV = new Vector2[oldVertCount + 1];
			if (mesh.UV != null) Array.Copy(mesh.UV, newUV, oldVertCount);

			// Center vertex.
			Vector2 centroid = Vector2.Zero;
			foreach (var p in outline) centroid += p;
			centroid /= outline.Count;

			newVerts[oldVertCount] = new Vector3(centroid.X, centroid.Y, z);
			newNormals[oldVertCount] = isStart ? -Vector3.UnitZ : Vector3.UnitZ;
			newUV[oldVertCount] = new Vector2(centroid.X, centroid.Y);

			int baseIndex = isStart ? 0 : outline.Count;

			int newIndexCount = mesh.Indices.Length + outline.Count * 3;
			var newIndices = new int[newIndexCount];
			Array.Copy(mesh.Indices, newIndices, mesh.Indices.Length);

			int writeIndex = mesh.Indices.Length;

			for (int i = 0; i < outline.Count; i++)
			{
				int i0 = baseIndex + i;
				int i1 = baseIndex + (i + 1) % outline.Count;

				if (isStart)
				{
					newIndices[writeIndex++] = oldVertCount;
					newIndices[writeIndex++] = i1;
					newIndices[writeIndex++] = i0;
				}
				else
				{
					newIndices[writeIndex++] = oldVertCount;
					newIndices[writeIndex++] = i0;
					newIndices[writeIndex++] = i1;
				}
			}

			mesh.Vertices = newVerts;
			mesh.Normals = newNormals;
			mesh.UV = newUV;
			mesh.Indices = newIndices;
			mesh.InvalidateBounds();
		}
	}
}
