using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Triangle-soup mesh description with per-vertex colors: every triangle
	/// stores its own three vertices, which makes flat shading and per-corner
	/// vertex colors trivially exact. Coordinates are local model space in
	/// meters, Y up.
	/// </summary>
	public sealed class ProceduralMesh
	{
		private readonly List<Vector3> vertices = new List<Vector3>();

		private readonly List<Vector4> colors = new List<Vector4>();

		/// <summary>Current vertex count (always a multiple of 3).</summary>
		public int VertexCount
		{
			get { return vertices.Count; }
		}

		/// <summary>Current triangle count.</summary>
		public int TriangleCount
		{
			get { return vertices.Count / 3; }
		}

		/// <summary>Appends one triangle; all three corners share one color.</summary>
		public void AddTriangle(Vector3 a, Vector3 b, Vector3 c, Vector4 color)
		{
			vertices.Add(a);
			vertices.Add(b);
			vertices.Add(c);

			colors.Add(color);
			colors.Add(color);
			colors.Add(color);
		}

		/// <summary>Appends a quad (two triangles); all four corners share one color.</summary>
		public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector4 color)
		{
			AddTriangle(a, b, c, color);
			AddTriangle(a, c, d, color);
		}

		/// <summary>Extracts the vertex position array.</summary>
		public Vector3[] ToVertexArray()
		{
			return vertices.ToArray();
		}

		/// <summary>Extracts the per-vertex color array (RGBA, one per vertex).</summary>
		public Vector4[] ToColorArray()
		{
			return colors.ToArray();
		}

		/// <summary>
		/// Replaces all vertex colors. <paramref name="newColors"/> must have
		/// exactly one entry per vertex.
		/// </summary>
		public void ReplaceColors(Vector4[] newColors)
		{
			if (newColors == null || newColors.Length != vertices.Count)
			{
				throw new ArgumentException(
					"Replacement colors must have exactly one entry per vertex.",
					nameof(newColors));
			}

			colors.Clear();

			colors.AddRange(newColors);
		}
	}

	/// <summary>
	/// Primitive emitters for <see cref="ProceduralMesh"/> — flat-shaded boxes,
	/// cylinders, cones and pyramids. Deterministic by construction (fixed
	/// tessellation, no randomness anywhere).
	/// </summary>
	public static class ProceduralPrimitives
	{
		/// <summary>
		/// Axis-aligned box. <paramref name="center"/> is the box center;
		/// <paramref name="size"/> the full extents.
		/// </summary>
		public static void AddBox(
			ProceduralMesh mesh,
			Vector3 center,
			Vector3 size,
			Vector4 color)
		{
			float hx = size.X * 0.5f;
			float hy = size.Y * 0.5f;
			float hz = size.Z * 0.5f;

			Vector3 p000 = new Vector3(center.X - hx, center.Y - hy, center.Z - hz);
			Vector3 p001 = new Vector3(center.X - hx, center.Y - hy, center.Z + hz);
			Vector3 p010 = new Vector3(center.X - hx, center.Y + hy, center.Z - hz);
			Vector3 p011 = new Vector3(center.X - hx, center.Y + hy, center.Z + hz);
			Vector3 p100 = new Vector3(center.X + hx, center.Y - hy, center.Z - hz);
			Vector3 p101 = new Vector3(center.X + hx, center.Y - hy, center.Z + hz);
			Vector3 p110 = new Vector3(center.X + hx, center.Y + hy, center.Z - hz);
			Vector3 p111 = new Vector3(center.X + hx, center.Y + hy, center.Z + hz);

			mesh.AddQuad(p001, p101, p111, p011, color); // +Z
			mesh.AddQuad(p100, p000, p010, p110, color); // -Z
			mesh.AddQuad(p101, p100, p110, p111, color); // +X
			mesh.AddQuad(p000, p001, p011, p010, color); // -X
			mesh.AddQuad(p011, p111, p110, p010, color); // +Y
			mesh.AddQuad(p000, p100, p101, p001, color); // -Y
		}

		/// <summary>
		/// Box spanning between two axis-aligned corners (convenience wrapper
		/// around <see cref="AddBox"/>).
		/// </summary>
		public static void AddBoxMinMax(
			ProceduralMesh mesh,
			Vector3 min,
			Vector3 max,
			Vector4 color)
		{
			AddBox(
				mesh,
				(min + max) * 0.5f,
				max - min,
				color);
		}

		/// <summary>
		/// Closed vertical cylinder around the Y axis. <paramref name="baseY"/>
		/// is the bottom cap plane; the cylinder extends <paramref name="height"/>
		/// upward.
		/// </summary>
		public static void AddCylinder(
			ProceduralMesh mesh,
			Vector3 center,
			float baseY,
			float radius,
			float height,
			int segments,
			Vector4 color)
		{
			float topY = baseY + height;

			for (int i = 0; i < segments; i++)
			{
				float a0 = (float)(i * 2.0 * Math.PI / segments);
				float a1 = (float)((i + 1) * 2.0 * Math.PI / segments);

				Vector3 bottom0 = new Vector3(
					center.X + radius * (float)Math.Cos(a0),
					baseY,
					center.Z + radius * (float)Math.Sin(a0));
				Vector3 bottom1 = new Vector3(
					center.X + radius * (float)Math.Cos(a1),
					baseY,
					center.Z + radius * (float)Math.Sin(a1));
				Vector3 top0 = new Vector3(bottom0.X, topY, bottom0.Z);
				Vector3 top1 = new Vector3(bottom1.X, topY, bottom1.Z);

				// Side.
				mesh.AddQuad(bottom0, bottom1, top1, top0, color);

				// Top and bottom caps (fanned per segment — flat shaded anyway).
				mesh.AddTriangle(new Vector3(center.X, topY, center.Z), top0, top1, color);
				mesh.AddTriangle(new Vector3(center.X, baseY, center.Z), bottom1, bottom0, color);
			}
		}

		/// <summary>
		/// Vertical cone around the Y axis: circular base at
		/// <paramref name="baseY"/>, apex at <paramref name="baseY"/> +
		/// <paramref name="height"/>.
		/// </summary>
		public static void AddCone(
			ProceduralMesh mesh,
			Vector3 center,
			float baseY,
			float radius,
			float height,
			int segments,
			Vector4 color)
		{
			Vector3 apex = new Vector3(center.X, baseY + height, center.Z);

			for (int i = 0; i < segments; i++)
			{
				float a0 = (float)(i * 2.0 * Math.PI / segments);
				float a1 = (float)((i + 1) * 2.0 * Math.PI / segments);

				Vector3 bottom0 = new Vector3(
					center.X + radius * (float)Math.Cos(a0),
					baseY,
					center.Z + radius * (float)Math.Sin(a0));
				Vector3 bottom1 = new Vector3(
					center.X + radius * (float)Math.Cos(a1),
					baseY,
					center.Z + radius * (float)Math.Sin(a1));

				mesh.AddTriangle(bottom0, bottom1, apex, color);

				mesh.AddTriangle(new Vector3(center.X, baseY, center.Z), bottom1, bottom0, color);
			}
		}

		/// <summary>
		/// Pyramid with an axis-aligned rectangular footprint at
		/// <paramref name="baseY"/> and an apex above the footprint center.
		/// </summary>
		public static void AddPyramid(
			ProceduralMesh mesh,
			Vector3 center,
			float baseY,
			float width,
			float depth,
			float height,
			Vector4 color)
		{
			float hx = width * 0.5f;
			float hz = depth * 0.5f;

			Vector3 c00 = new Vector3(center.X - hx, baseY, center.Z - hz);
			Vector3 c01 = new Vector3(center.X - hx, baseY, center.Z + hz);
			Vector3 c10 = new Vector3(center.X + hx, baseY, center.Z - hz);
			Vector3 c11 = new Vector3(center.X + hx, baseY, center.Z + hz);

			Vector3 apex = new Vector3(center.X, baseY + height, center.Z);

			mesh.AddTriangle(c01, c11, apex, color); // +Z
			mesh.AddTriangle(c10, c00, apex, color); // -Z
			mesh.AddTriangle(c11, c10, apex, color); // +X
			mesh.AddTriangle(c00, c01, apex, color); // -X
			mesh.AddQuad(c01, c00, c10, c11, color); // base
		}
	}
}
