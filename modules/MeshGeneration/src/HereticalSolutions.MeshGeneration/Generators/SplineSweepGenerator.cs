using System;
using System.Numerics;

using HereticalSolutions.Splines;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Sweeps a 2D profile along a spline using parallel-transport frames.
	/// Per-node roll and scale channels are applied. UV.u runs around the
	/// profile outline (distance-normalized), UV.v along the path.
	/// </summary>
	public static class SplineSweepGenerator
	{
		public static MeshData Sweep(
			ISpline path,
			IProfile2D profile,
			int rings = 32,
			bool capStart = false,
			bool capEnd = true,
			bool uvDistanceNormalized = true)
		{
			var outline = profile.Outline;

			if (outline.Count < 2)
			{
				throw new ArgumentException("Profile must have at least 2 points");
			}

			bool profileClosed = profile.Closed;

			var b = new MeshBuilder();

			float profileLength = profile.OutlineLength;

			// Sample the path at `rings` stations, evenly by normalized distance.
			for (int ring = 0; ring <= rings; ring++)
			{
				float nd = ring / (float)rings;

				var sample = path.SampleAtNormalizedDistance(nd);

				// Frame: tangent T, normal N, binormal B.
				Vector3 T = sample.Tangent;
				Vector3 N = sample.Normal;
				Vector3 B = sample.Binormal;

				float scale = sample.Scale;

				float vCoord = uvDistanceNormalized
					? nd
					: sample.Distance;

				// Emit one ring of vertices around the profile.
				int outlineCount = outline.Count;

				// Closed profiles get +1 seam vertex for UV continuity; the
				// outline itself has outline.Count unique points.
				int vertsThisRing = profileClosed ? outlineCount + 1 : outlineCount;

				for (int i = 0; i < vertsThisRing; i++)
				{
					int idx = i % outlineCount;

					Vector2 p2 = outline[idx] * scale;

					// Map profile XY into the frame: X along N, Y along B.
					Vector3 world = sample.Position
						+ N * p2.X
						+ B * p2.Y;

					// Normal: profile outward direction (approximate from
					// outline tangent).
					Vector2 next2 = outline[(idx + 1) % outlineCount];

					Vector2 tangent2 = next2 - outline[idx];

					if (tangent2.LengthSquared() > 1e-10f)
					{
						tangent2 = Vector2.Normalize(tangent2);
					}

					Vector2 normal2 = new Vector2(-tangent2.Y, tangent2.X);

					Vector3 normal3 = NumericsSafeNormalize(
						N * normal2.X + B * normal2.Y,
						N);

					float uCoord = profileLength > 1e-8f
						? (i / (float)outlineCount)
						: 0f;

					b.AddVertex(world, normal3, new Vector2(uCoord, vCoord));
				}
			}

			// Stitch rings.
			int ringSize = profileClosed ? outline.Count + 1 : outline.Count;

			for (int ring = 0; ring < rings; ring++)
			{
				for (int i = 0; i < ringSize - 1; i++)
				{
					int i0 = ring * ringSize + i;
					int i1 = i0 + 1;
					int i2 = i0 + ringSize;
					int i3 = i2 + 1;

					b.AddQuad(i0, i2, i3, i1);
				}
			}

			var mesh = b.Build();

			// Caps (simple fan — works for convex profiles; concave profiles
			// would route through g3 triangulation, deferred).
			if (capStart)
			{
				AddCap(mesh, path, profile, 0, true);
			}

			if (capEnd)
			{
				AddCap(mesh, path, profile, rings, false);
			}

			return mesh;
		}

		private static void AddCap(
			MeshData mesh,
			ISpline path,
			IProfile2D profile,
			int ringIndex,
			bool isStart)
		{
			// Fan cap: add a center vertex + triangles to the ring.
			// Rebuild via MeshBuilder is cleaner — for v1 we append to the
			// existing arrays.
			var outline = profile.Outline;
			bool closed = profile.Closed;

			if (!closed)
			{
				return; // Open profiles aren't capped.
			}

			float nd = ringIndex == 0 ? 0f : 1f;

			var sample = path.SampleAtNormalizedDistance(nd);

			Vector3 T = sample.Tangent;
			Vector3 N = sample.Normal;
			Vector3 B = sample.Binormal;

			float scale = sample.Scale;

			// New vertex + index arrays.
			int oldVertCount = mesh.VertexCount;

			var newVerts = new Vector3[oldVertCount + 1];
			Array.Copy(mesh.Vertices, newVerts, oldVertCount);

			var newNormals = new Vector3[oldVertCount + 1];
			if (mesh.Normals != null)
			{
				Array.Copy(mesh.Normals, newNormals, oldVertCount);
			}

			var newUV = new Vector2[oldVertCount + 1];
			if (mesh.UV != null)
			{
				Array.Copy(mesh.UV, newUV, oldVertCount);
			}

			// Center vertex.
			newVerts[oldVertCount] = sample.Position;
			newNormals[oldVertCount] = isStart ? -T : T;
			newUV[oldVertCount] = new Vector2(0.5f, 0.5f);

			// Ring base index.
			int ringSize = outline.Count + 1;
			int ringBase = ringIndex * ringSize;

			// Triangles from center to each outline edge.
			int newIndexCount = mesh.Indices.Length + outline.Count * 3;

			var newIndices = new int[newIndexCount];

			Array.Copy(mesh.Indices, newIndices, mesh.Indices.Length);

			int writeIndex = mesh.Indices.Length;

			for (int i = 0; i < outline.Count; i++)
			{
				int i0 = ringBase + i;
				int i1 = ringBase + i + 1;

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

		private static Vector3 NumericsSafeNormalize(Vector3 v, Vector3 fallback)
		{
			float lenSq = v.LengthSquared();

			if (lenSq < 1e-10f)
			{
				return fallback;
			}

			return v / MathF.Sqrt(lenSq);
		}
	}
}
