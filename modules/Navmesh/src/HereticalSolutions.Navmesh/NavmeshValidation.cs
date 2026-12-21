using System.Collections.Generic;

using System.Numerics;

namespace HereticalSolutions.Navmesh
{
	/// <summary>
	/// Sanity checks for generated navmesh data. Used by builders to compute
	/// <see cref="INavmesh.IsValid"/> and by tests to assert on output quality.
	/// </summary>
	public static class NavmeshValidation
	{
		/// <summary>
		/// Validates raw navmesh buffers, appending human-readable issues to
		/// <paramref name="issues"/> (may be null — treated as discard).
		/// </summary>
		/// <returns>True when the buffers describe a usable navmesh.</returns>
		public static bool Validate(
			IReadOnlyList<Vector3> vertices,
			IReadOnlyList<int> triangles,
			List<string> issues = null)
		{
			bool valid = true;

			if (vertices == null || vertices.Count < 3)
			{
				issues?.Add("Navmesh has fewer than 3 vertices.");
				valid = false;
			}

			if (triangles == null || triangles.Count < 3 || triangles.Count % 3 != 0)
			{
				issues?.Add($"Triangle index buffer must contain a positive multiple of 3 entries, was {triangles?.Count ?? -1}.");
				valid = false;
			}

			if (vertices != null)
			{
				for (int i = 0; i < vertices.Count; i++)
				{
					var v = vertices[i];

					if (float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z)
						|| float.IsInfinity(v.X) || float.IsInfinity(v.Y) || float.IsInfinity(v.Z))
					{
						issues?.Add($"Vertex {i} contains NaN or infinity: {v}.");
						valid = false;
						break; // one report is enough — NaN scans are bake-time, not hot path
					}
				}
			}

			if (vertices != null && triangles != null)
			{
				int vertexCount = vertices.Count;
				int degenerateCount = 0;

				for (int i = 0; i + 2 < triangles.Count; i += 3)
				{
					int i0 = triangles[i];
					int i1 = triangles[i + 1];
					int i2 = triangles[i + 2];

					if ((uint)i0 >= (uint)vertexCount
						|| (uint)i1 >= (uint)vertexCount
						|| (uint)i2 >= (uint)vertexCount)
					{
						issues?.Add($"Triangle {i / 3} references out-of-range vertex index ({i0}, {i1}, {i2}) for {vertexCount} vertices.");
						valid = false;
						break;
					}

					if (i0 == i1 || i1 == i2 || i0 == i2)
						degenerateCount++;
				}

				// A handful of degenerate triangles is normal Recast output; a
				// buffer that is MOSTLY degenerate indicates a broken build.
				if (triangles.Count > 0 && degenerateCount * 2 > triangles.Count / 3)
				{
					issues?.Add($"Navmesh is mostly degenerate triangles ({degenerateCount} of {triangles.Count / 3}).");
					valid = false;
				}
			}

			return valid;
		}
	}
}