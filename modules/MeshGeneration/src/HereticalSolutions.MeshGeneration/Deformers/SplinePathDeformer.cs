using System;
using System.Numerics;

using HereticalSolutions.Splines;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Deforms an existing mesh along a spline ("curve a wall/house along a
	/// path", "twist along the spline"). Vertices are mapped from a source
	/// axis onto the spline's arc-length, then re-expressed in the local
	/// parallel-transport frame (with roll + twist applied).
	/// </summary>
	public static class SplinePathDeformer
	{
		/// <param name="source">The mesh to deform along the path.</param>
		/// <param name="path">The path the mesh is bent onto.</param>
		/// <param name="axis">0=X, 1=Y, 2=Z — the source mesh's long axis.</param>
		/// <param name="twistDegreesPerUnit">Extra twist along the path.</param>
		public static MeshData Deform(
			MeshData source,
			ISpline path,
			int axis = 0,
			float twistDegreesPerUnit = 0f)
		{
			if (source?.Vertices == null || source.VertexCount == 0)
			{
				return source;
			}

			var bounds = source.Bounds;

			Vector3 axisDir = axis switch
			{
				0 => Vector3.UnitX,
				1 => Vector3.UnitY,
				_ => Vector3.UnitZ
			};

			float axisMin = Vector3.Dot(bounds.Min, axisDir);
			float axisMax = Vector3.Dot(bounds.Max, axisDir);
			float axisSpan = axisMax - axisMin;

			if (axisSpan < 1e-8f)
			{
				return source;
			}

			float pathLength = path.Length;

			var result = new MeshData
			{
				Vertices = new Vector3[source.VertexCount],
				Indices = (int[])source.Indices.Clone(),
				UV = source.UV != null ? (Vector2[])source.UV.Clone() : null,
				Colors = source.Colors != null ? (Math.Color32[])source.Colors.Clone() : null,
				Submeshes = source.Submeshes
			};

			bool hasTwist = System.Math.Abs(twistDegreesPerUnit) > 1e-5f;

			for (int i = 0; i < source.VertexCount; i++)
			{
				Vector3 v = source.Vertices[i];

				// Normalized position along the source axis.
				float s = (Vector3.Dot(v, axisDir) - axisMin) / axisSpan;

				// Sample the path.
				var sample = path.SampleAtNormalizedDistance(s);

				// Lateral offset of the vertex from the axis line.
				Vector3 onAxis = axisDir * Vector3.Dot(v, axisDir);
				Vector3 lateral = v - onAxis;

				// Map lateral into the frame's N/B plane.
				// X↔N, Y↔B (when axis=X). For other axes the lateral
				// components are read off in the two remaining directions.
				GetLateralComponents(axis, lateral, out float latA, out float latB);

				Vector3 frameN = sample.Normal;
				Vector3 frameB = sample.Binormal;

				// Apply extra twist.
				if (hasTwist)
				{
					float twistRad = twistDegreesPerUnit
						* (System.MathF.PI / 180f)
						* sample.Distance;

					var twistRot = Quaternion.CreateFromAxisAngle(
						sample.Tangent, twistRad);

					frameN = Vector3.Transform(frameN, twistRot);
					frameB = Vector3.Transform(frameB, twistRot);
				}

				// Apply per-node scale.
				float scale = sample.Scale;

				result.Vertices[i] = sample.Position
					+ frameN * (latA * scale)
					+ frameB * (latB * scale);
			}

			result.InvalidateBounds();

			MeshDataOps.RecalculateNormals(result);

			return result;
		}

		private static void GetLateralComponents(
			int axis,
			Vector3 lateral,
			out float a,
			out float b)
		{
			switch (axis)
			{
				case 0: a = lateral.Y; b = lateral.Z; break;
				case 1: a = lateral.X; b = lateral.Z; break;
				default: a = lateral.X; b = lateral.Y; break;
			}
		}
	}
}
