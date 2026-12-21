using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Math;

namespace HereticalSolutions.MeshGeneration
{
	/// <summary>
	/// Fluent mesh builder. Accumulates vertices/attributes/indices, supports
	/// quads and submeshes, builds a <see cref="MeshData"/>.
	/// </summary>
	public sealed class MeshBuilder
	{
		private readonly List<Vector3> _vertices = new List<Vector3>();

		private readonly List<Vector3> _normals = new List<Vector3>();

		private readonly List<Vector4> _tangents = new List<Vector4>();

		private readonly List<Vector2> _uv = new List<Vector2>();

		private readonly List<Color32> _colors = new List<Color32>();

		private readonly List<int> _indices = new List<int>();

		private readonly List<(int start, int count)> _submeshes =
			new List<(int, int)>();

		private bool _hasNormals;

		private bool _hasTangents;

		private bool _hasUV;

		private bool _hasColors;

		private int _currentSubmeshStart = -1;

		public int VertexCount => _vertices.Count;

		public int AddVertex(
			Vector3 position,
			Vector3 normal = default,
			Vector2 uv = default,
			Vector4 tangent = default,
			Color32 color = default)
		{
			_vertices.Add(position);

			if (normal != default) { _normals.Add(normal); _hasNormals = true; }
			if (uv != default) { _uv.Add(uv); _hasUV = true; }
			if (tangent != default) { _tangents.Add(tangent); _hasTangents = true; }
			if (color.A != 0 || color.R != 0 || color.G != 0 || color.B != 0)
			{
				_colors.Add(color); _hasColors = true;
			}

			return _vertices.Count - 1;
		}

		public void AddTriangle(int a, int b, int c)
		{
			_indices.Add(a);
			_indices.Add(b);
			_indices.Add(c);
		}

		/// <summary>Two triangles (a,b,c) and (a,c,d) — CCW quad.</summary>
		public void AddQuad(int a, int b, int c, int d)
		{
			AddTriangle(a, b, c);
			AddTriangle(a, c, d);
		}

		public void BeginSubmesh()
		{
			_currentSubmeshStart = _indices.Count;
		}

		public void EndSubmesh()
		{
			if (_currentSubmeshStart >= 0)
			{
				_submeshes.Add((
					_currentSubmeshStart,
					_indices.Count - _currentSubmeshStart));

				_currentSubmeshStart = -1;
			}
		}

		public MeshData Build()
		{
			// Close any open submesh.
			if (_currentSubmeshStart >= 0)
			{
				EndSubmesh();
			}

			return new MeshData
			{
				Vertices = _vertices.ToArray(),
				Normals = _hasNormals ? PadToCount(_normals, _vertices.Count) : null,
				Tangents = _hasTangents ? PadToCount(_tangents, _vertices.Count) : null,
				UV = _hasUV ? PadToCount(_uv, _vertices.Count) : null,
				Colors = _hasColors ? PadToCount(_colors, _vertices.Count) : null,
				Indices = _indices.ToArray(),
				Submeshes = _submeshes.Count > 0 ? _submeshes.ToArray() : null
			};
		}

		private static T[] PadToCount<T>(List<T> source, int count)
		{
			if (source.Count == count)
			{
				return source.ToArray();
			}

			var result = new T[count];

			for (int i = 0; i < source.Count && i < count; i++)
			{
				result[i] = source[i];
			}

			return result;
		}
	}
}
