using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Unity.Editor
{
	/// <summary>
	/// Minimal deterministic JSON writer/reader for the editor tooling's
	/// persistence formats (pipeline settings, build-exclusion manifest).
	///
	/// <para>TODO(Persistence): same seam as
	/// AssetPipeline.Tracking/TrackingJson.cs — the Persistence core is not
	/// referenced by the editor tooling; referencing it would break the
	/// self-enforced layering. <see cref="TrackingJson"/> itself is internal
	/// to the Tracking assembly, so the editor tooling carries its own
	/// strictly-escaped, bounds-checked pair (precedent:
	/// AssetPipeline.Archives/ArchiveDirectorySerializer.cs).</para>
	///
	/// Guarantees:
	///  - writer output is byte-deterministic: object members are written in
	///    ordinal key order, no whitespace, minimal escaping
	///    (<c>\" \\ \b \f \n \r \t</c> plus <c> </c> for other control
	///    characters);
	///  - the reader is bounds-checked, enforces a nesting-depth cap, and throws
	///    <see cref="FormatException"/> on malformed input — corrupt content
	///    never parses silently;
	///  - values materialize as <see cref="Dictionary{TKey,TValue}"/> of
	///    string→object, <see cref="List{T}"/> of object, <see cref="string"/>,
	///    <see cref="long"/>, <see cref="bool"/> or null. Numbers are
	///    integer-only (the persisted formats carry no fractional values).
	/// </summary>
	internal static class EditorJson
	{
		private const int MaxDepth = 16;

		// ------------------------------------------------------------------
		// Writer
		// ------------------------------------------------------------------

		/// <summary>
		/// Serializes a value graph (dictionaries, lists, strings, longs, bools,
		/// null) deterministically: object members in ordinal key order.
		/// </summary>
		public static void AppendValue(StringBuilder builder, object value)
		{
			if (value == null)
			{
				builder.Append("null");

				return;
			}

			if (value is bool boolValue)
			{
				builder.Append(boolValue ? "true" : "false");

				return;
			}

			if (value is long longValue)
			{
				builder.Append(longValue.ToString(CultureInfo.InvariantCulture));

				return;
			}

			if (value is int intValue)
			{
				builder.Append(intValue.ToString(CultureInfo.InvariantCulture));

				return;
			}

			if (value is string stringValue)
			{
				AppendEscaped(builder, stringValue);

				return;
			}

			IDictionary<string, object> dictionary = value as IDictionary<string, object>;

			if (dictionary != null)
			{
				var keys = new List<string>(dictionary.Keys);

				keys.Sort(StringComparer.Ordinal);

				builder.Append('{');

				for (int i = 0; i < keys.Count; i++)
				{
					if (i > 0)
						builder.Append(',');

					AppendEscaped(builder, keys[i]);

					builder.Append(':');

					AppendValue(builder, dictionary[keys[i]]);
				}

				builder.Append('}');

				return;
			}

			IEnumerable sequence = value as IEnumerable;

			if (sequence != null)
			{
				builder.Append('[');

				bool first = true;

				foreach (object item in sequence)
				{
					if (!first)
						builder.Append(',');

					first = false;

					AppendValue(builder, item);
				}

				builder.Append(']');

				return;
			}

			throw new ArgumentException(
				"Unsupported value type for JSON serialization: " + value.GetType().Name,
				nameof(value));
		}

		/// <summary>Appends a strictly-escaped JSON string literal.</summary>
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

		// ------------------------------------------------------------------
		// Reader
		// ------------------------------------------------------------------

		/// <summary>
		/// Parses a JSON document whose root must be an object. Throws
		/// <see cref="FormatException"/> on malformed input.
		/// </summary>
		public static Dictionary<string, object> ParseObject(string json)
		{
			object value = Parse(json);

			Dictionary<string, object> result = value as Dictionary<string, object>;

			if (result == null)
				throw new FormatException("JSON root is not an object.");

			return result;
		}

		/// <summary>
		/// Parses any JSON value graph. Throws <see cref="FormatException"/> on
		/// malformed input.
		/// </summary>
		public static object Parse(string json)
		{
			if (string.IsNullOrEmpty(json))
				throw new FormatException("Empty JSON document.");

			int i = 0;

			SkipWhitespace(json, ref i);

			object result = ParseValue(json, ref i, 0);

			SkipWhitespace(json, ref i);

			if (i != json.Length)
				throw new FormatException("Trailing content after JSON document at position " + i + ".");

			return result;
		}

		private static object ParseValue(string json, ref int i, int depth)
		{
			if (depth > MaxDepth)
				throw new FormatException("JSON nesting too deep (max " + MaxDepth + ").");

			if (i >= json.Length)
				throw new FormatException("Unexpected end of JSON document.");

			switch (json[i])
			{
				case '{': return ParseObjectValue(json, ref i, depth);
				case '[': return ParseArray(json, ref i, depth);
				case '"': return ParseString(json, ref i);
				case 't': return ParseLiteral(json, ref i, "true", true);
				case 'f': return ParseLiteral(json, ref i, "false", false);
				case 'n': return ParseLiteral(json, ref i, "null", null);
				default: return ParseNumber(json, ref i);
			}
		}

		private static Dictionary<string, object> ParseObjectValue(string json, ref int i, int depth)
		{
			var result = new Dictionary<string, object>(StringComparer.Ordinal);

			i++; // consume '{'

			SkipWhitespace(json, ref i);

			if (i < json.Length && json[i] == '}')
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

				if (i >= json.Length)
					throw new FormatException("Unterminated JSON object.");

				if (json[i] == ',')
				{
					i++;

					continue;
				}

				if (json[i] == '}')
				{
					i++;

					return result;
				}

				throw new FormatException("Expected ',' or '}' at position " + i + ".");
			}
		}

		private static List<object> ParseArray(string json, ref int i, int depth)
		{
			var result = new List<object>();

			i++; // consume '['

			SkipWhitespace(json, ref i);

			if (i < json.Length && json[i] == ']')
			{
				i++;

				return result;
			}

			while (true)
			{
				SkipWhitespace(json, ref i);

				result.Add(ParseValue(json, ref i, depth + 1));

				SkipWhitespace(json, ref i);

				if (i >= json.Length)
					throw new FormatException("Unterminated JSON array.");

				if (json[i] == ',')
				{
					i++;

					continue;
				}

				if (json[i] == ']')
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

				if (c == '\\')
				{
					if (i >= json.Length)
						throw new FormatException("Unterminated JSON escape sequence.");

					char escape = json[i++];

					switch (escape)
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

							int codePoint;

							if (!int.TryParse(
								json.Substring(i, 4),
								NumberStyles.HexNumber,
								CultureInfo.InvariantCulture,
								out codePoint))
							{
								throw new FormatException("Malformed \\u escape sequence at position " + i + ".");
							}

							builder.Append((char)codePoint);

							i += 4;

							break;
						}
						default:
							throw new FormatException("Unknown escape sequence '\\" + escape + "'.");
					}

					continue;
				}

				if (c < 0x20)
					throw new FormatException("Unescaped control character in JSON string at position " + (i - 1) + ".");

				builder.Append(c);
			}
		}

		private static object ParseNumber(string json, ref int i)
		{
			int start = i;

			if (i < json.Length && json[i] == '-')
				i++;

			while (i < json.Length && json[i] >= '0' && json[i] <= '9')
				i++;

			if (i == start || (i == start + 1 && json[start] == '-'))
				throw new FormatException("Malformed number at position " + start + ".");

			if (i < json.Length && (json[i] == '.' || json[i] == 'e' || json[i] == 'E'))
				throw new FormatException("Fractional numbers are not supported at position " + start + ".");

			long value;

			if (!long.TryParse(
				json.Substring(start, i - start),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out value))
			{
				throw new FormatException("Malformed number at position " + start + ".");
			}

			return value;
		}

		private static object ParseLiteral(string json, ref int i, string literal, object value)
		{
			if (i + literal.Length > json.Length
				|| string.CompareOrdinal(json, i, literal, 0, literal.Length) != 0)
			{
				throw new FormatException("Malformed literal at position " + i + ".");
			}

			i += literal.Length;

			return value;
		}

		private static void SkipWhitespace(string json, ref int i)
		{
			while (i < json.Length)
			{
				char c = json[i];

				if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
					return;

				i++;
			}
		}

		private static void Expect(string json, ref int i, char expected)
		{
			if (i >= json.Length || json[i] != expected)
				throw new FormatException("Expected '" + expected + "' at position " + i + ".");

			i++;
		}
	}
}
