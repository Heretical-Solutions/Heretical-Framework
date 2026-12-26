using System;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Minimal FBX 7.2 ASCII writer for single-geometry models: vertices,
	/// polygon vertex indices, a per-vertex color layer (LayerElementColor)
	/// and a per-vertex normal layer (LayerElementNormal), plus a Model node
	/// connected to the root so DCC tools resolve the geometry.
	///
	/// <para>The output is deliberately a small, well-defined subset — it is
	/// the sample's own interchange format between the procedural generator
	/// and the AP3 importer, written deterministically (invariant culture,
	/// fixed field order) so bakes are byte-stable.</para>
	/// </summary>
	public static class FbxAsciiWriter
	{
		/// <summary>Text prefix that identifies this writer's FBX-ASCII output.</summary>
		public const string HeaderMarker = "; FBX 7.2.0 project file";

		/// <summary>
		/// Serializes a triangle-soup mesh (positions + per-vertex colors) to
		/// FBX 7200 ASCII. Vertex colors are written as an IndexToDirect
		/// LayerElementColor keyed on <paramref name="polygonVertexIndices"/> —
		/// the ByPolygonVertex color mapping of the format.
		/// </summary>
		/// <param name="modelName">Model node name.</param>
		/// <param name="vertices">Vertex positions.</param>
		/// <param name="colors">Per-vertex RGBA colors (one per vertex).</param>
		/// <param name="polygonVertexIndices">
		/// Triangle indices in standard FBX encoding: per polygon, the last
		/// index is bitwise-complemented (index ^ -1) to mark the end.
		/// </param>
		public static string WriteModel(
			string modelName,
			Vector3[] vertices,
			Vector4[] colors,
			int[] polygonVertexIndices)
		{
			if (vertices == null)
				throw new ArgumentNullException(nameof(vertices));

			if (colors == null || colors.Length != vertices.Length)
			{
				throw new ArgumentException(
					"Exactly one color per vertex is required.",
					nameof(colors));
			}

			if (polygonVertexIndices == null || polygonVertexIndices.Length % 3 != 0)
			{
				throw new ArgumentException(
					"Triangle index buffer length must be a multiple of 3.",
					nameof(polygonVertexIndices));
			}

			var builder = new StringBuilder(vertices.Length * 48);

			// ---- header (compact: FBXVersion must land inside the first 64
			// bytes — that is the AP3 importer probe window) ----
			builder.Append(HeaderMarker).Append('\n');
			builder.Append("FBXHeaderExtension:  {\n");
			builder.Append("\tFBXVersion: 7200\n");
			builder.Append("}\n");
			builder.Append("GlobalSettings:  {\n");
			builder.Append("\tVersion: 1000\n");
			builder.Append("}\n");

			// ---- objects ----
			builder.Append("Objects:  {\n");

			builder.Append("\tGeometry: 1000000, \"Geometry::\", \"Mesh\" {\n");

			AppendNumberArray(builder, "\t\tVertices: *", vertices);

			AppendIndexArrayNested(builder, "\t\tPolygonVertexIndex: *", polygonVertexIndices);

			// ---- normals (flat: computed per face corner) ----
			Vector3[] normals = ComputeFlatNormals(vertices);

			builder.Append("\t\tLayerElementNormal: 0 {\n");
			builder.Append("\t\t\tMappingInformationType: \"ByPolygonVertex\"\n");
			builder.Append("\t\t\tReferenceInformationType: \"Direct\"\n");
			AppendNumberArrayNested(builder, "\t\t\tNormals: *", normals);
			builder.Append("\t\t}\n");

			// ---- vertex colors ----
			builder.Append("\t\tLayerElementColor: 0 {\n");
			builder.Append("\t\t\tMappingInformationType: \"ByPolygonVertex\"\n");
			builder.Append("\t\t\tReferenceInformationType: \"IndexToDirect\"\n");
			AppendNumberArrayNested(builder, "\t\t\tColors: *", colors);

			// The color index buffer is identical to the polygon vertex index
			// buffer (color per polygon corner).
			AppendIndexArrayNested(builder, "\t\t\tColorIndex: *", polygonVertexIndices);
			builder.Append("\t\t}\n");

			builder.Append("\t}\n");

			builder.Append("\tModel: 2000000, \"Model::")
				.Append(Escape(modelName))
				.Append("\", \"Mesh\" {\n");
			builder.Append("\t\tVersion: 232\n");
			builder.Append("\t\tProperties70:  {\n");
			builder.Append("\t\t\tP: \"Lcl Translation\", \"Lcl Translation\", \"\", \"A\",0,0,0\n");
			builder.Append("\t\t}\n");
			builder.Append("\t}\n");

			builder.Append("}\n");

			// ---- connections ----
			builder.Append("Connections:  {\n");
			builder.Append("\tC: \"OO\",1000000,2000000\n");
			builder.Append("\tC: \"OO\",2000000,0\n");
			builder.Append("}\n");

			return builder.ToString();
		}

		/// <summary>
		/// Converts a flat triangle index buffer (0-based, every value ≥ 0) to
		/// the FBX polygon encoding (last index of each polygon is ^-1).
		/// </summary>
		public static int[] EncodeTrianglePolygonIndices(int[] indices)
		{
			int[] result = (int[])indices.Clone();

			for (int i = 2; i < result.Length; i += 3)
				result[i] = result[i] ^ -1;

			return result;
		}

		private static Vector3[] ComputeFlatNormals(Vector3[] vertices)
		{
			var normals = new Vector3[vertices.Length];

			for (int i = 0; i < vertices.Length; i += 3)
			{
				Vector3 edge1 = vertices[i + 1] - vertices[i];
				Vector3 edge2 = vertices[i + 2] - vertices[i];

				Vector3 normal = Vector3.Cross(edge1, edge2);

				if (normal.LengthSquared() > 1e-12f)
					normal = Vector3.Normalize(normal);
				else
					normal = Vector3.UnitY;

				normals[i] = normal;
				normals[i + 1] = normal;
				normals[i + 2] = normal;
			}

			return normals;
		}

		private static void AppendNumberArray(
			StringBuilder builder,
			string prefix,
			Vector3[] values)
		{
			builder.Append(prefix).Append(values.Length * 3).Append(" {\n");

			builder.Append("\t\t\ta: ");

			for (int i = 0; i < values.Length; i++)
			{
				if (i > 0)
					builder.Append(',');

				AppendFloat(builder, values[i].X);
				builder.Append(',');
				AppendFloat(builder, values[i].Y);
				builder.Append(',');
				AppendFloat(builder, values[i].Z);
			}

			builder.Append('\n');

			builder.Append("\t\t}\n");
		}

		private static void AppendNumberArrayNested(
			StringBuilder builder,
			string prefix,
			Vector3[] values)
		{
			builder.Append(prefix).Append(values.Length * 3).Append(" {\n");

			builder.Append("\t\t\t\ta: ");

			for (int i = 0; i < values.Length; i++)
			{
				if (i > 0)
					builder.Append(',');

				AppendFloat(builder, values[i].X);
				builder.Append(',');
				AppendFloat(builder, values[i].Y);
				builder.Append(',');
				AppendFloat(builder, values[i].Z);
			}

			builder.Append('\n');

			builder.Append("\t\t\t}\n");
		}

		private static void AppendNumberArrayNested(
			StringBuilder builder,
			string prefix,
			Vector4[] values)
		{
			builder.Append(prefix).Append(values.Length * 4).Append(" {\n");

			builder.Append("\t\t\t\ta: ");

			for (int i = 0; i < values.Length; i++)
			{
				if (i > 0)
					builder.Append(',');

				AppendFloat(builder, values[i].X);
				builder.Append(',');
				AppendFloat(builder, values[i].Y);
				builder.Append(',');
				AppendFloat(builder, values[i].Z);
				builder.Append(',');
				AppendFloat(builder, values[i].W);
			}

			builder.Append('\n');

			builder.Append("\t\t\t}\n");
		}

		private static void AppendIndexArrayNested(StringBuilder builder, string prefix, int[] values)
		{
			builder.Append(prefix).Append(values.Length).Append(" {\n");

			builder.Append("\t\t\t\ta: ");

			for (int i = 0; i < values.Length; i++)
			{
				if (i > 0)
					builder.Append(',');

				builder.Append(values[i].ToString(CultureInfo.InvariantCulture));
			}

			builder.Append('\n');

			builder.Append("\t\t\t}\n");
		}

		private static void AppendFloat(StringBuilder builder, float value)
		{
			// "R" round-trip formatting keeps importer round-trips bit-exact.
			builder.Append(value.ToString("R", CultureInfo.InvariantCulture));
		}

		private static string Escape(string value)
		{
			return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
		}
	}
}
