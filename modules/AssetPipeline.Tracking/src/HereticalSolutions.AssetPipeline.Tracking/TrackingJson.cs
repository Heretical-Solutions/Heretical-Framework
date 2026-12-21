using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Minimal deterministic JSON writer/reader shared by the tracking
	/// persistence formats (<c>.assetmeta</c>, <c>.tracker-root</c>).
	///
	/// Guarantees:
	///  - writer output is byte-deterministic: fields are written in the exact
	///    order callers append them, no whitespace, minimal escaping
	///    (<c>\" \\ \b \f \n \r \t</c> plus <c> </c> for other control
	///    characters);
	///  - the reader is bounds-checked, enforces a nesting-depth cap, and throws
	///    <see cref="FormatException"/> on malformed input — corrupt metadata
	///    never parses silently;
	///  - unknown object members are skipped by the reader, so newer writers
	///    stay forward-compatible with older readers.
	/// </summary>
	internal static class TrackingJson
	{
		private const int MaxDepth = 16;

		// ------------------------------------------------------------------
		// Writer
		// ------------------------------------------------------------------

		public static void AppendEscaped(StringBuilder builder, string value)
		{
			builder.Append('"');

			if (value != null)
			{
				for (int i = 0; i < value.Length; i++)
				{
					char c = value[i];

					switch (c)
					{
						case '"': builder.Append("\\\""); break;
						case '\\': builder.Append("\\\\"); break;
						case '\b': builder.Append("\\b"); break;
						case '\f': builder.Append("\\f"); break;
						case '\n': builder.Append("\\n"); break;
						case '\r': builder.Append("\\r"); break;
						case '\t': builder.Append("\\t"); break;
						default:
						{
							if (c < 0x20)
							{
								builder.Append("\\u");
								builder.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
							}
							else
							{
								builder.Append(c);
							}

							break;
						}
					}
				}
			}

			builder.Append('"');
		}

		public static void AppendBool(StringBuilder builder, bool value)
		{
			builder.Append(value ? "true" : "false");
		}

		// ------------------------------------------------------------------
		// Reader
		// ------------------------------------------------------------------

		/// <summary>
		/// Parses a JSON object into member name → value. Values are
		/// <see cref="string"/>, <see cref="bool"/>, <see cref="long"/>, or
		/// <see cref="List{T}"/> of those (arrays of scalars).
		/// </summary>
		public static Dictionary<string, object> ParseObject(string json)
		{
			if (string.IsNullOrEmpty(json))
				throw new FormatException("Empty JSON document.");

			int i = 0;

			SkipWhitespace(json, ref i);

			Dictionary<string, object> result = ParseObject(json, ref i, 0);

			SkipWhitespace(json, ref i);

			if (i != json.Length)
				throw new FormatException("Trailing content after JSON document at position " + i + ".");

			return result;
		}

		private static Dictionary<string, object> ParseObject(string json, ref int i, int depth)
		{
			if (depth > MaxDepth)
				throw new FormatException("JSON nesting too deep (max " + MaxDepth + ").");

			Expect(json, ref i, '{');

			var result = new Dictionary<string, object>(StringComparer.Ordinal);

			SkipWhitespace(json, ref i);

			if (Peek(json, i) == '}')
			{
				i++;

				return result;
			}

			while (true)
			{
				SkipWhitespace(json, ref i);

				string key = ParseString(json, ref i);

				SkipWhitespace(json, ref i);

				Expect(json, ref i, ':');

				SkipWhitespace(json, ref i);

				result[key] = ParseValue(json, ref i, depth + 1);

				SkipWhitespace(json, ref i);

				char c = Peek(json, i);

				if (c == ',')
				{
					i++;

					continue;
				}

				if (c == '}')
				{
					i++;

					return result;
				}

				throw new FormatException("Expected ',' or '}' at position " + i + ".");
			}
		}

		private static object ParseValue(string json, ref int i, int depth)
		{
			if (depth > MaxDepth)
				throw new FormatException("JSON nesting too deep (max " + MaxDepth + ").");

			char c = Peek(json, i);

			if (c == '"')
				return ParseString(json, ref i);

			if (c == '[')
				return ParseArray(json, ref i, depth + 1);

			if (c == 't')
			{
				ExpectLiteral(json, ref i, "true");

				return true;
			}

			if (c == 'f')
			{
				ExpectLiteral(json, ref i, "false");

				return false;
			}

			if (c == '-' || (c >= '0' && c <= '9'))
				return ParseNumber(json, ref i);

			throw new FormatException("Unsupported JSON value at position " + i + ".");
		}

		private static List<object> ParseArray(string json, ref int i, int depth)
		{
			Expect(json, ref i, '[');

			var result = new List<object>();

			SkipWhitespace(json, ref i);

			if (Peek(json, i) == ']')
			{
				i++;

				return result;
			}

			while (true)
			{
				SkipWhitespace(json, ref i);

				result.Add(ParseValue(json, ref i, depth));

				SkipWhitespace(json, ref i);

				char c = Peek(json, i);

				if (c == ',')
				{
					i++;

					continue;
				}

				if (c == ']')
				{
					i++;

					return result;
				}

				throw new FormatException("Expected ',' or ']' at position " + i + ".");
			}
		}

		private static string ParseString(string json, ref int i)
		{
			Expect(json, ref i, '"');

			var builder = new StringBuilder();

			while (true)
			{
				if (i >= json.Length)
					throw new FormatException("Unterminated JSON string.");

				char c = json[i++];

				if (c == '"')
					return builder.ToString();

				if (c != '\\')
				{
					builder.Append(c);

					continue;
				}

				if (i >= json.Length)
					throw new FormatException("Truncated JSON escape sequence.");

				char escaped = json[i++];

				switch (escaped)
				{
					case '"': builder.Append('"'); break;
					case '\\': builder.Append('\\'); break;
					case '/': builder.Append('/'); break;
					case 'b': builder.Append('\b'); break;
					case 'f': builder.Append('\f'); break;
					case 'n': builder.Append('\n'); break;
					case 'r': builder.Append('\r'); break;
					case 't': builder.Append('\t'); break;
					case 'u':
					{
						if (i + 4 > json.Length)
							throw new FormatException("Truncated \\u escape sequence.");

						int code = int.Parse(
							json.Substring(i, 4),
							NumberStyles.HexNumber,
							CultureInfo.InvariantCulture);

						builder.Append((char)code);

						i += 4;

						break;
					}
					default:
						throw new FormatException("Unknown JSON escape sequence '\\" + escaped + "'.");
				}
			}
		}

		private static long ParseNumber(string json, ref int i)
		{
			int start = i;

			if (Peek(json, i) == '-')
				i++;

			while (i < json.Length && json[i] >= '0' && json[i] <= '9')
				i++;

			string digits = json.Substring(start, i - start);

			try
			{
				return long.Parse(digits, CultureInfo.InvariantCulture);
			}
			catch (Exception exception)
			{
				throw new FormatException("Invalid JSON number at position " + start + ".", exception);
			}
		}

		private static void ExpectLiteral(string json, ref int i, string literal)
		{
			for (int k = 0; k < literal.Length; k++)
			{
				if (i >= json.Length || json[i] != literal[k])
					throw new FormatException("Invalid JSON literal at position " + i + ".");

				i++;
			}
		}

		private static char Peek(string json, int i)
		{
			if (i >= json.Length)
				throw new FormatException("Unexpected end of JSON document.");

			return json[i];
		}

		private static void Expect(string json, ref int i, char c)
		{
			if (i >= json.Length || json[i] != c)
				throw new FormatException("Expected '" + c + "' at position " + i + ".");

			i++;
		}

		private static void SkipWhitespace(string json, ref int i)
		{
			while (i < json.Length && char.IsWhiteSpace(json[i]))
				i++;
		}
	}
}
