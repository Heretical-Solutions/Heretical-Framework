using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Parsed result of the sample's FBX-ASCII subset: one mesh with positions,
	/// triangle indices (0-based, non-negative) and per-vertex colors.
	/// </summary>
	public sealed class FbxAsciiModel
	{
		/// <summary>Model node name.</summary>
		public string ModelName = string.Empty;

		/// <summary>Vertex positions.</summary>
		public Vector3[] Vertices = new Vector3[0];

		/// <summary>Per-vertex RGBA colors.</summary>
		public Vector4[] Colors = new Vector4[0];

		/// <summary>Triangle indices (0-based, three per triangle).</summary>
		public int[] Indices = new int[0];
	}

	/// <summary>
	/// Minimal parser for the FBX 7.2 ASCII subset emitted by
	/// <see cref="FbxAsciiWriter"/>. Reads the Geometry block's Vertices,
	/// PolygonVertexIndex, the LayerElementColor block's Colors and ColorIndex
	/// arrays, and the Model node name. This is intentionally NOT a general
	/// FBX parser — it exists to consume the sample's own writer output, which
	/// is what makes the generate → export → import loop verifiable headlessly.
	/// </summary>
	public static class FbxAsciiReader
	{
		/// <summary>
		/// Cheap header sniff for <c>IAssetImporter.Probe</c>: the first 64
		/// bytes must look like an FBX ASCII file (an FBX comment header
		/// containing the FBX version marker), and must not look like binary
		/// FBX ("Kaydara FBX Binary").
		/// </summary>
		public static bool ProbeHeader(ReadOnlySpan<byte> header)
		{
			if (header.Length == 0)
				return false;

			string text = BytesToAscii(header);

			// Binary FBX starts with the magic "Kaydara FBX Binary  \x00" —
			// explicitly NOT this importer's job.
			if (text.StartsWith("Kaydara FBX Binary", StringComparison.Ordinal))
				return false;

			if (text.IndexOf("FBXVersion", StringComparison.Ordinal) < 0)
				return false;

			// ASCII FBX files conventionally start with a "; FBX" comment or go
			// straight into the FBXHeaderExtension block.
			if (text.StartsWith("; FBX", StringComparison.Ordinal)
				|| text.StartsWith(";FBX", StringComparison.Ordinal)
				|| text.StartsWith("FBXHeaderExtension", StringComparison.Ordinal))
			{
				return true;
			}

			return false;
		}

		/// <summary>Parses the FBX-ASCII text into an <see cref="FbxAsciiModel"/>.</summary>
		public static FbxAsciiModel Parse(string text)
		{
			if (string.IsNullOrEmpty(text))
				throw new FormatException("FBX-ASCII source is empty.");

			// ---- vertices ----
			float[] positionComponents = ParseNumberArray(text, "Vertices");

			if (positionComponents.Length % 3 != 0)
				throw new FormatException("Vertices array length is not a multiple of 3.");

			var vertices = new Vector3[positionComponents.Length / 3];

			for (int i = 0; i < vertices.Length; i++)
			{
				vertices[i] = new Vector3(
					positionComponents[i * 3],
					positionComponents[i * 3 + 1],
					positionComponents[i * 3 + 2]);
			}

			// ---- polygons ----
			int[] polygonIndices = ParseIndexArray(text, "PolygonVertexIndex");

			var triangles = new List<int>(polygonIndices.Length);

			var currentPolygon = new List<int>(4);

			for (int i = 0; i < polygonIndices.Length; i++)
			{
				int encoded = polygonIndices[i];

				if (encoded < 0)
				{
					// End-of-polygon marker: the stored value is index ^ -1.
					currentPolygon.Add(encoded ^ -1);

					// Fan-triangulate (our writer emits triangles, so this is
					// normally a single triangle per polygon).
					for (int t = 1; t + 1 < currentPolygon.Count; t++)
					{
						triangles.Add(currentPolygon[0]);
						triangles.Add(currentPolygon[t]);
						triangles.Add(currentPolygon[t + 1]);
					}

					currentPolygon.Clear();
				}
				else
				{
					currentPolygon.Add(encoded);
				}
			}

			if (currentPolygon.Count > 0)
				throw new FormatException("PolygonVertexIndex ended mid-polygon.");

			// ---- colors ----
			float[] colorComponents = ParseNumberArray(text, "Colors");

			if (colorComponents.Length % 4 != 0)
				throw new FormatException("Colors array length is not a multiple of 4.");

			var palette = new Vector4[colorComponents.Length / 4];

			for (int i = 0; i < palette.Length; i++)
			{
				palette[i] = new Vector4(
					colorComponents[i * 4],
					colorComponents[i * 4 + 1],
					colorComponents[i * 4 + 2],
					colorComponents[i * 4 + 3]);
			}

			int[] colorIndex = ParseIndexArray(text, "ColorIndex");

			// ColorIndex mirrors PolygonVertexIndex (ByPolygonVertex +
			// IndexToDirect): decode the ^-1 end markers into plain indices and
			// expand triangles the same way as the geometry indices.
			var cornerColorIndices = new List<int>(colorIndex.Length);

			for (int i = 0; i < colorIndex.Length; i++)
			{
				int encoded = colorIndex[i];

				cornerColorIndices.Add(encoded < 0 ? encoded ^ -1 : encoded);
			}

			if (cornerColorIndices.Count != polygonIndices.Length)
			{
				throw new FormatException(string.Format(
					CultureInfo.InvariantCulture,
					"ColorIndex length ({0}) does not match PolygonVertexIndex length ({1}).",
					cornerColorIndices.Count,
					polygonIndices.Length));
			}

			var colors = new Vector4[vertices.Length];

			for (int i = 0; i < cornerColorIndices.Count; i++)
			{
				int paletteIndex = cornerColorIndices[i];

				if (paletteIndex < 0 || paletteIndex >= palette.Length)
					throw new FormatException("ColorIndex references a color outside the palette.");

				// Corner i of the polygon index buffer maps to the vertex the
				// (decoded) polygon index references. Because the writer emits
				// triangles, polygon corner i is also triangle-soup corner i.
				int vertexIndex = polygonIndices[i] < 0
					? polygonIndices[i] ^ -1
					: polygonIndices[i];

				if (vertexIndex < 0 || vertexIndex >= vertices.Length)
					throw new FormatException("PolygonVertexIndex references a missing vertex.");

				colors[vertexIndex] = palette[paletteIndex];
			}

			// ---- model name ----
			string modelName = ParseModelName(text);

			return new FbxAsciiModel
			{
				ModelName = modelName,
				Vertices = vertices,
				Colors = colors,
				Indices = triangles.ToArray(),
			};
		}

		// ------------------------------------------------------------------
		// Section scanning
		// ------------------------------------------------------------------

		private static float[] ParseNumberArray(string text, string arrayName)
		{
			string body = ExtractArrayBody(text, arrayName);

			var values = new List<float>();

			int index = 0;

			while (index < body.Length)
			{
				SkipSeparators(body, ref index);

				if (index >= body.Length)
					break;

				int start = index;

				while (index < body.Length && body[index] != ',')
					index++;

				string token = body.Substring(start, index - start).Trim();

				if (token.Length == 0)
					continue;

				float value;

				if (!float.TryParse(
					token,
					NumberStyles.Float | NumberStyles.AllowExponent,
					CultureInfo.InvariantCulture,
					out value))
				{
					throw new FormatException("Invalid number in '" + arrayName + "': '" + token + "'.");
				}

				values.Add(value);
			}

			return values.ToArray();
		}

		private static int[] ParseIndexArray(string text, string arrayName)
		{
			string body = ExtractArrayBody(text, arrayName);

			var values = new List<int>();

			int index = 0;

			while (index < body.Length)
			{
				SkipSeparators(body, ref index);

				if (index >= body.Length)
					break;

				int start = index;

				while (index < body.Length && body[index] != ',')
					index++;

				string token = body.Substring(start, index - start).Trim();

				if (token.Length == 0)
					continue;

				int value;

				if (!int.TryParse(
					token,
					NumberStyles.Integer,
					CultureInfo.InvariantCulture,
					out value))
				{
					throw new FormatException("Invalid index in '" + arrayName + "': '" + token + "'.");
				}

				values.Add(value);
			}

			return values.ToArray();
		}

		/// <summary>
		/// Locates "<paramref name="arrayName"/>: *count { a: ... }" and returns
		/// the text inside the outermost braces of that declaration.
		/// </summary>
		private static string ExtractArrayBody(string text, string arrayName)
		{
			int nameIndex = text.IndexOf(arrayName + ":", StringComparison.Ordinal);

			if (nameIndex < 0)
				throw new FormatException("FBX-ASCII source has no '" + arrayName + "' array.");

			int open = text.IndexOf('{', nameIndex);

			if (open < 0)
				throw new FormatException("'" + arrayName + "' has no array body.");

			// Find the matching close brace; brace depth counts only braces
			// outside string literals.
			int depth = 0;

			bool inString = false;

			for (int i = open; i < text.Length; i++)
			{
				char c = text[i];

				if (c == '"')
					inString = !inString;

				if (inString)
					continue;

				if (c == '{')
					depth++;
				else if (c == '}')
				{
					depth--;

					if (depth == 0)
						return text.Substring(open + 1, i - open - 1);
				}
			}

			throw new FormatException("Unbalanced braces in '" + arrayName + "'.");
		}

		private static string ParseModelName(string text)
		{
			int index = text.IndexOf("Model: ", StringComparison.Ordinal);

			if (index < 0)
				return string.Empty;

			int nameStart = text.IndexOf("\"Model::", index, StringComparison.Ordinal);

			if (nameStart < 0)
				return string.Empty;

			nameStart += "\"Model::".Length;

			int nameEnd = text.IndexOf('"', nameStart);

			if (nameEnd < 0)
				return string.Empty;

			return text.Substring(nameStart, nameEnd - nameStart);
		}

		private static void SkipSeparators(string body, ref int index)
		{
			while (index < body.Length)
			{
				char c = body[index];

				if (c == ',' || char.IsWhiteSpace(c))
				{
					index++;

					continue;
				}

				// "a:" prefix of the array body.
				if (c == 'a' && index + 1 < body.Length && body[index + 1] == ':')
				{
					index += 2;

					continue;
				}

				break;
			}
		}

		private static string BytesToAscii(ReadOnlySpan<byte> bytes)
		{
			var chars = new char[bytes.Length];

			for (int i = 0; i < bytes.Length; i++)
				chars[i] = (char)bytes[i];

			return new string(chars);
		}
	}
}
