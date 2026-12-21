using System.Collections.Generic;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// <see cref="ITextMeshWriter"/> writing into pooled Unity arrays and applying them
	/// to a target <see cref="Mesh"/>. Handles faux styles (italic shear in geometry,
	/// bold via a UV2 distance-shift channel read by the shader) and groups quads into
	/// submeshes by bucket key (one per font atlas, plus the sprite atlas) via per-bucket
	/// index lists, so interleaved keys stay correct.
	/// Buffers grow monotonically and are retained — zero per-rebuild allocation once
	/// warm (D7: private pooling, no framework dependency for one pool).
	/// </summary>
	public sealed class MeshTextMeshWriter : ITextMeshWriter
	{
		private const float ItalicShear = 0.25f;

		private const float BoldThresholdShift = 0.05f;

		private readonly Mesh _mesh;

		private Vector3[] _positions = new Vector3[64];
		private Vector2[] _uvs = new Vector2[64];
		private Vector2[] _uv2s = new Vector2[64];
		private Color[] _colors = new Color[64];

		private int _vertexCount;

		// Per-bucket index lists (keys compared by reference).
		private readonly List<object> _bucketKeys = new List<object>();
		private readonly List<List<int>> _bucketIndices = new List<List<int>>();

		public MeshTextMeshWriter(Mesh mesh)
		{
			_mesh = mesh;
		}

		public int VertexCount => _vertexCount;

		/// <summary>Total triangle-index count across all buckets.</summary>
		public int IndexCount
		{
			get
			{
				int total = 0;
				foreach (var list in _bucketIndices)
					total += list.Count;
				return total;
			}
		}

		/// <summary>Bucket keys in first-seen order (component maps these to materials).</summary>
		public IReadOnlyList<object> BucketKeys => _bucketKeys;

		public void Begin(int glyphCapacityHint)
		{
			_vertexCount = 0;
			foreach (var list in _bucketIndices)
				list.Clear();

			int neededVertices = glyphCapacityHint * 4;

			if (_positions.Length < neededVertices)
			{
				int capacity = Mathf.NextPowerOfTwo(neededVertices);
				_positions = new Vector3[capacity];
				_uvs = new Vector2[capacity];
				_uv2s = new Vector2[capacity];
				_colors = new Color[capacity];
			}
		}

		public void WriteGlyph(in GlyphQuad quad, in GlyphColor color, EFontStyle styles, object submeshKey)
		{
			int b = _vertexCount;

			var c = new Color(color.R, color.G, color.B, color.A);

			float xMin = quad.XMin;
			float xMax = quad.XMax;
			float yMin = quad.YMin;
			float yMax = quad.YMax;

			// Faux italic: shear the quad to the right, proportional to height.
			if ((styles & EFontStyle.Italic) != 0)
				xMax += (yMax - yMin) * ItalicShear;

			// Faux bold: UV2.x carries a coverage-threshold shift read by the shader.
			float boldShift = (styles & EFontStyle.Bold) != 0 ? BoldThresholdShift : 0f;

			_positions[b + 0] = new Vector3(xMin, yMin, 0f);
			_positions[b + 1] = new Vector3(xMax, yMin, 0f);
			_positions[b + 2] = new Vector3(xMax, yMax, 0f);
			_positions[b + 3] = new Vector3(xMin, yMax, 0f);

			_uvs[b + 0] = new Vector2(quad.UMin, quad.VMin);
			_uvs[b + 1] = new Vector2(quad.UMax, quad.VMin);
			_uvs[b + 2] = new Vector2(quad.UMax, quad.VMax);
			_uvs[b + 3] = new Vector2(quad.UMin, quad.VMax);

			_uv2s[b + 0] = new Vector2(boldShift, 0f);
			_uv2s[b + 1] = new Vector2(boldShift, 0f);
			_uv2s[b + 2] = new Vector2(boldShift, 0f);
			_uv2s[b + 3] = new Vector2(boldShift, 0f);

			_colors[b + 0] = c;
			_colors[b + 1] = c;
			_colors[b + 2] = c;
			_colors[b + 3] = c;

			_vertexCount += 4;

			var indices = GetBucket(submeshKey);
			indices.Add(b + 0);
			indices.Add(b + 2);
			indices.Add(b + 1);
			indices.Add(b + 0);
			indices.Add(b + 3);
			indices.Add(b + 2);
		}

		private List<int> GetBucket(object key)
		{
			if (key == null)
				key = MeshBucketKeys.BaseFont;

			for (int i = 0; i < _bucketKeys.Count; i++)
				if (ReferenceEquals(_bucketKeys[i], key))
					return _bucketIndices[i];

			_bucketKeys.Add(key);
			var list = new List<int>(64);
			_bucketIndices.Add(list);
			return list;
		}

		public void End()
		{
			if (_mesh == null)
				return;

			_mesh.Clear(keepVertexLayout: false);

			_mesh.indexFormat = _vertexCount <= 65535
				? UnityEngine.Rendering.IndexFormat.UInt16
				: UnityEngine.Rendering.IndexFormat.UInt32;

			_mesh.SetVertices(_positions, 0, _vertexCount);
			_mesh.SetUVs(0, _uvs, 0, _vertexCount);
			_mesh.SetUVs(1, _uv2s, 0, _vertexCount);
			_mesh.SetColors(_colors, 0, _vertexCount);

			int submeshCount = Mathf.Max(1, _bucketKeys.Count);
			_mesh.subMeshCount = submeshCount;

			for (int s = 0; s < _bucketKeys.Count; s++)
			{
				var indices = _bucketIndices[s];
				_mesh.SetTriangles(indices, 0, indices.Count, s, false);
			}

			_mesh.RecalculateBounds();
		}
	}
}
