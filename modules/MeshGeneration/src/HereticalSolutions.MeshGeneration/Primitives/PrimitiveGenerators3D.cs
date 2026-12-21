using System;
using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	public static class PrimitiveGenerators3D
	{
		#region UV Sphere

		public static MeshData UVSphere(
			float radius = 0.5f,
			int rings = 16,
			int sectors = 32)
		{
			var b = new MeshBuilder();

			rings = System.Math.Max(2, rings);
			sectors = System.Math.Max(3, sectors);

			// +1 on sectors for the UV seam duplicate.
			for (int r = 0; r <= rings; r++)
			{
				float phi = r / (float)rings * MathF.PI; // 0..π (top→bottom)

				float sinPhi = MathF.Sin(phi);
				float cosPhi = MathF.Cos(phi);

				for (int s = 0; s <= sectors; s++)
				{
					float theta = s / (float)sectors * MathF.PI * 2f;

					float x = sinPhi * MathF.Cos(theta);
					float y = cosPhi;
					float z = sinPhi * MathF.Sin(theta);

					var normal = new Vector3(x, y, z);

					b.AddVertex(
						normal * radius,
						normal,
						new Vector2(s / (float)sectors, r / (float)rings));
				}
			}

			int stride = sectors + 1;

			for (int r = 0; r < rings; r++)
			{
				for (int s = 0; s < sectors; s++)
				{
					int i0 = r * stride + s;
					int i1 = i0 + 1;
					int i2 = i0 + stride;
					int i3 = i2 + 1;

					b.AddQuad(i0, i1, i3, i2); // CCW from outside
				}
			}

			return b.Build();
		}

		#endregion

		#region Icosphere

		public static MeshData Icosphere(float radius = 0.5f, int subdivisions = 1)
		{
			// Start from the 12-vertex icosahedron.
			float t = (1f + MathF.Sqrt(5f)) / 2f;

			var verts = new System.Collections.Generic.List<Vector3>
			{
				Vector3.Normalize(new Vector3(-1, t, 0)),
				Vector3.Normalize(new Vector3(1, t, 0)),
				Vector3.Normalize(new Vector3(-1, -t, 0)),
				Vector3.Normalize(new Vector3(1, -t, 0)),
				Vector3.Normalize(new Vector3(0, -1, t)),
				Vector3.Normalize(new Vector3(0, 1, t)),
				Vector3.Normalize(new Vector3(0, -1, -t)),
				Vector3.Normalize(new Vector3(0, 1, -t)),
				Vector3.Normalize(new Vector3(t, 0, -1)),
				Vector3.Normalize(new Vector3(t, 0, 1)),
				Vector3.Normalize(new Vector3(-t, 0, -1)),
				Vector3.Normalize(new Vector3(-t, 0, 1))
			};

			var faces = new System.Collections.Generic.List<int>
			{
				0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
				1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
				3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
				4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
			};

			// Subdivide.
			for (int s = 0; s < subdivisions; s++)
			{
				SubdivideIcosphere(verts, faces);
			}

			// Emit.
			var b = new MeshBuilder();

			foreach (var v in verts)
			{
				var normal = Vector3.Normalize(v);

				b.AddVertex(
					normal * radius,
					normal,
					uv: new Vector2(
						0.5f + MathF.Atan2(normal.Z, normal.X) / (MathF.PI * 2f),
						0.5f - MathF.Asin(normal.Y) / MathF.PI));
			}

			for (int i = 0; i < faces.Count; i += 3)
			{
				b.AddTriangle(faces[i], faces[i + 1], faces[i + 2]);
			}

			return b.Build();
		}

		private static void SubdivideIcosphere(
			System.Collections.Generic.List<Vector3> verts,
			System.Collections.Generic.List<int> faces)
		{
			var midCache = new System.Collections.Generic.Dictionary<long, int>();

			int GetMidpoint(int a, int b)
			{
				long key = a < b
					? ((long)a << 32) | (uint)b
					: ((long)b << 32) | (uint)a;

				if (midCache.TryGetValue(key, out int cached))
				{
					return cached;
				}

				Vector3 mid = Vector3.Normalize(
					(verts[a] + verts[b]) * 0.5f);

				int index = verts.Count;

				verts.Add(mid);

				midCache[key] = index;

				return index;
			}

			var newFaces = new System.Collections.Generic.List<int>();

			for (int i = 0; i < faces.Count; i += 3)
			{
				int a = faces[i];
				int bI = faces[i + 1];
				int c = faces[i + 2];

				int ab = GetMidpoint(a, bI);
				int bc = GetMidpoint(bI, c);
				int ca = GetMidpoint(c, a);

				newFaces.Add(a); newFaces.Add(ab); newFaces.Add(ca);
				newFaces.Add(bI); newFaces.Add(bc); newFaces.Add(ab);
				newFaces.Add(c); newFaces.Add(ca); newFaces.Add(bc);
				newFaces.Add(ab); newFaces.Add(bc); newFaces.Add(ca);
			}

			faces.Clear();
			faces.AddRange(newFaces);
		}

		#endregion

		#region Cylinder / Cone

		public static MeshData Cylinder(
			float bottomRadius = 0.5f,
			float topRadius = 0.5f,
			float height = 1f,
			int radialSegments = 32,
			int heightSegments = 1,
			bool capped = true)
		{
			var b = new MeshBuilder();

			radialSegments = System.Math.Max(3, radialSegments);
			heightSegments = System.Math.Max(1, heightSegments);

			// Side.
			for (int h = 0; h <= heightSegments; h++)
			{
				float v = h / (float)heightSegments;
				float y = (v - 0.5f) * height;
				float radius = bottomRadius + (topRadius - bottomRadius) * v;

				for (int s = 0; s <= radialSegments; s++)
				{
					float theta = s / (float)radialSegments * MathF.PI * 2f;

					float ca = MathF.Cos(theta);
					float sa = MathF.Sin(theta);

					// Slope of the wall for normal.
					float slope = (bottomRadius - topRadius) / height;
					var normal = Vector3.Normalize(new Vector3(ca, slope, sa));

					b.AddVertex(
						new Vector3(ca * radius, y, sa * radius),
						normal,
						new Vector2(s / (float)radialSegments, v));
				}
			}

			int stride = radialSegments + 1;

			for (int h = 0; h < heightSegments; h++)
			{
				for (int s = 0; s < radialSegments; s++)
				{
					int i0 = h * stride + s;
					int i1 = i0 + 1;
					int i2 = i0 + stride;
					int i3 = i2 + 1;

					b.AddQuad(i0, i2, i3, i1);
				}
			}

			// Caps.
			if (capped)
			{
				AddCap(b, bottomRadius, -height / 2f, radialSegments, false);
				AddCap(b, topRadius, height / 2f, radialSegments, true);
			}

			return b.Build();
		}

		private static void AddCap(
			MeshBuilder b,
			float radius,
			float y,
			int segments,
			bool top)
		{
			if (radius < 1e-6f)
			{
				return;
			}

			Vector3 normal = top ? Vector3.UnitY : -Vector3.UnitY;

			int center = b.AddVertex(new Vector3(0, y, 0), normal, new Vector2(0.5f, 0.5f));

			for (int s = 0; s <= segments; s++)
			{
				float theta = s / (float)segments * MathF.PI * 2f;
				float ca = MathF.Cos(theta);
				float sa = MathF.Sin(theta);

				b.AddVertex(
					new Vector3(ca * radius, y, sa * radius),
					normal,
					new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
			}

			int baseIndex = center + 1;

			for (int s = 0; s < segments; s++)
			{
				if (top)
				{
					b.AddTriangle(center, baseIndex + s + 1, baseIndex + s);
				}
				else
				{
					b.AddTriangle(center, baseIndex + s, baseIndex + s + 1);
				}
			}
		}

		public static MeshData Cone(
			float radius = 0.5f,
			float height = 1f,
			int radialSegments = 32,
			bool capped = true)
		{
			return Cylinder(radius, 0f, height, radialSegments, 1, capped);
		}

		#endregion

		#region Capsule

		public static MeshData Capsule(
			float radius = 0.5f,
			float height = 1f,
			int rings = 8,
			int sectors = 16)
		{
			var b = new MeshBuilder();

			rings = System.Math.Max(2, rings);
			sectors = System.Math.Max(3, sectors);

			float cylinderHalf = System.Math.Max(0f, height / 2f - radius);

			// Top hemisphere + cylinder + bottom hemisphere.
			int totalRings = rings * 2 + 1; // top rings + equator + bottom rings

			for (int r = 0; r <= totalRings; r++)
			{
				float v = r / (float)totalRings; // 0..1 top→bottom
				float phi = v * MathF.PI;

				float sinPhi = MathF.Sin(phi);
				float cosPhi = MathF.Cos(phi);

				float y = cosPhi * radius;

				// Offset for the cylindrical middle.
				if (y > 0)
				{
					y += cylinderHalf;
				}
				else
				{
					y -= cylinderHalf;
				}

				for (int s = 0; s <= sectors; s++)
				{
					float theta = s / (float)sectors * MathF.PI * 2f;
					float x = sinPhi * MathF.Cos(theta);
					float z = sinPhi * MathF.Sin(theta);

					var normal = Vector3.Normalize(new Vector3(x, cosPhi, z));

					b.AddVertex(
						new Vector3(x * radius, y, z * radius),
						normal,
						new Vector2(s / (float)sectors, v));
				}
			}

			int stride = sectors + 1;

			for (int r = 0; r < totalRings; r++)
			{
				for (int s = 0; s < sectors; s++)
				{
					int i0 = r * stride + s;
					int i1 = i0 + 1;
					int i2 = i0 + stride;
					int i3 = i2 + 1;

					b.AddQuad(i0, i1, i3, i2);
				}
			}

			return b.Build();
		}

		#endregion

		#region Torus

		public static MeshData Torus(
			float majorRadius = 0.5f,
			float minorRadius = 0.2f,
			int majorSegments = 32,
			int minorSegments = 16)
		{
			var b = new MeshBuilder();

			for (int i = 0; i <= majorSegments; i++)
			{
				float u = i / (float)majorSegments * MathF.PI * 2f;
				float cu = MathF.Cos(u);
				float su = MathF.Sin(u);

				for (int j = 0; j <= minorSegments; j++)
				{
					float v = j / (float)minorSegments * MathF.PI * 2f;
					float cv = MathF.Cos(v);
					float sv = MathF.Sin(v);

					float x = (majorRadius + minorRadius * cv) * cu;
					float y = minorRadius * sv;
					float z = (majorRadius + minorRadius * cv) * su;

					var normal = new Vector3(cv * cu, sv, cv * su);

					b.AddVertex(
						new Vector3(x, y, z),
						normal,
						new Vector2(i / (float)majorSegments, j / (float)minorSegments));
				}
			}

			int stride = minorSegments + 1;

			for (int i = 0; i < majorSegments; i++)
			{
				for (int j = 0; j < minorSegments; j++)
				{
					int i0 = i * stride + j;
					int i1 = i0 + 1;
					int i2 = i0 + stride;
					int i3 = i2 + 1;

					b.AddQuad(i0, i1, i3, i2);
				}
			}

			return b.Build();
		}

		#endregion

		#region Platonic solids

		public static MeshData Tetrahedron(float radius = 0.5f)
		{
			var b = new MeshBuilder();

			var v = new[]
			{
				Vector3.Normalize(new Vector3(1, 1, 1)) * radius,
				Vector3.Normalize(new Vector3(1, -1, -1)) * radius,
				Vector3.Normalize(new Vector3(-1, 1, -1)) * radius,
				Vector3.Normalize(new Vector3(-1, -1, 1)) * radius
			};

			int[] faces = { 0, 1, 2, 0, 3, 1, 0, 2, 3, 1, 3, 2 };

			foreach (var p in v)
			{
				b.AddVertex(p, Vector3.Normalize(p));
			}

			for (int i = 0; i < faces.Length; i += 3)
			{
				b.AddTriangle(faces[i], faces[i + 1], faces[i + 2]);
			}

			var mesh = b.Build();
			MeshDataOps.RecalculateNormals(mesh);
			return mesh;
		}

		public static MeshData Octahedron(float radius = 0.5f)
		{
			var b = new MeshBuilder();

			var v = new[]
			{
				Vector3.UnitX * radius, -Vector3.UnitX * radius,
				Vector3.UnitY * radius, -Vector3.UnitY * radius,
				Vector3.UnitZ * radius, -Vector3.UnitZ * radius
			};

			int[] faces =
			{
				2, 0, 4,  2, 4, 1,  2, 1, 5,  2, 5, 0,
				3, 4, 0,  3, 1, 4,  3, 5, 1,  3, 0, 5
			};

			foreach (var p in v)
			{
				b.AddVertex(p, Vector3.Normalize(p));
			}

			for (int i = 0; i < faces.Length; i += 3)
			{
				b.AddTriangle(faces[i], faces[i + 1], faces[i + 2]);
			}

			var mesh = b.Build();
			MeshDataOps.RecalculateNormals(mesh);
			return mesh;
		}

		public static MeshData Icosahedron(float radius = 0.5f)
		{
			// Icosphere with 0 subdivisions.
			return PrimitiveGenerators3D.Icosphere(radius, 0);
		}

		public static MeshData Dodecahedron(float radius = 0.5f)
		{
			// Dual of icosahedron — approximate with a subdivided icosphere.
			// Full dual-face construction is a v1.1 item.
			return PrimitiveGenerators3D.Icosphere(radius, 1);
		}

		#endregion

		#region Prism / Pyramid

		public static MeshData Prism(int sides = 6, float radius = 0.5f, float height = 1f)
		{
			return Cylinder(radius, radius, height, System.Math.Max(3, sides), 1, true);
		}

		public static MeshData Pyramid(float baseSize = 1f, float height = 1f)
		{
			var b = new MeshBuilder();

			float hb = baseSize / 2f;
			float h = height;

			// Base quad (4 corners) + apex.
			int i0 = b.AddVertex(new Vector3(-hb, 0, -hb), -Vector3.UnitY, new Vector2(0, 0));
			int i1 = b.AddVertex(new Vector3(hb, 0, -hb), -Vector3.UnitY, new Vector2(1, 0));
			int i2 = b.AddVertex(new Vector3(hb, 0, hb), -Vector3.UnitY, new Vector2(1, 1));
			int i3 = b.AddVertex(new Vector3(-hb, 0, hb), -Vector3.UnitY, new Vector2(0, 1));

			b.AddQuad(i0, i2, i1, i0); // base (two tris, down-facing)
			b.AddQuad(i0, i3, i2, i1);

			int apex = b.AddVertex(new Vector3(0, h, 0), Vector3.UnitY);

			// Four triangular sides.
			b.AddTriangle(i0, i1, apex);
			b.AddTriangle(i1, i2, apex);
			b.AddTriangle(i2, i3, apex);
			b.AddTriangle(i3, i0, apex);

			var mesh = b.Build();
			MeshDataOps.RecalculateNormals(mesh);
			return mesh;
		}

		#endregion

		#region Tube

		public static MeshData Tube(
			float innerRadius = 0.3f,
			float outerRadius = 0.5f,
			float height = 1f,
			int segments = 32)
		{
			var b = new MeshBuilder();

			// Outer wall + inner wall + top ring + bottom ring.
			void Wall(float radius, bool flip)
			{
				int baseIndex = b.VertexCount;

				for (int s = 0; s <= segments; s++)
				{
					float theta = s / (float)segments * MathF.PI * 2f;
					float ca = MathF.Cos(theta);
					float sa = MathF.Sin(theta);

					b.AddVertex(new Vector3(ca * radius, -height / 2f, sa * radius),
						uv: new Vector2(s / (float)segments, 0));
					b.AddVertex(new Vector3(ca * radius, height / 2f, sa * radius),
						uv: new Vector2(s / (float)segments, 1));
				}

				for (int s = 0; s < segments; s++)
				{
					int i0 = baseIndex + s * 2;
					int i1 = i0 + 1;
					int i2 = i0 + 2;
					int i3 = i0 + 3;

					if (flip)
					{
						b.AddQuad(i0, i1, i3, i2);
					}
					else
					{
						b.AddQuad(i0, i1, i3, i2);
					}
				}
			}

			Wall(outerRadius, false);
			Wall(innerRadius, true);

			// Top/bottom ring strips.
			void RingStrip(float y, bool flip)
			{
				int baseIndex = b.VertexCount;

				for (int s = 0; s <= segments; s++)
				{
					float theta = s / (float)segments * MathF.PI * 2f;
					float ca = MathF.Cos(theta);
					float sa = MathF.Sin(theta);

					b.AddVertex(new Vector3(ca * innerRadius, y, sa * innerRadius));
					b.AddVertex(new Vector3(ca * outerRadius, y, sa * outerRadius));
				}

				for (int s = 0; s < segments; s++)
				{
					int i0 = baseIndex + s * 2;
					int i1 = i0 + 1;
					int i2 = i0 + 2;
					int i3 = i0 + 3;

					if (flip)
					{
						b.AddQuad(i0, i1, i3, i2);
					}
					else
					{
						b.AddQuad(i0, i1, i3, i2);
					}
				}
			}

			RingStrip(height / 2f, false);
			RingStrip(-height / 2f, true);

			var mesh = b.Build();
			MeshDataOps.RecalculateNormals(mesh);
			return mesh;
		}

		#endregion
	}
}
