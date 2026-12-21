using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Minimal JSON value model + tokenizer/parser for the manifest
	/// serializer. Supports objects, arrays, strings (with \uXXXX escapes),
	/// numbers (invariant culture), true/false/null — the full JSON grammar.
	/// Whitespace is insignificant and skipped. Not a hot path: manifests
	/// are written at bake time and read at world load.
	/// </summary>
	internal sealed class JsonValue
	{
		public enum JsonKind
		{
			Object,
			Array,
			String,
			Number,
			True,
			False,
			Null,
		}

		public JsonKind Kind;

		/// <summary>Object entries in document order (Kind == Object).</summary>
		public List<KeyValuePair<string, JsonValue>> Fields;

		/// <summary>Array elements (Kind == Array).</summary>
		public List<JsonValue> Items;

		/// <summary>String payload (Kind == String).</summary>
		public string Text;

		/// <summary>Raw numeric text (Kind == Number).</summary>
		public string Number;

		public static JsonValue Object()
		{
			return new JsonValue
			{
				Kind = JsonKind.Object,
				Fields = new List<KeyValuePair<string, JsonValue>>(),
			};
		}

		public static JsonValue Array()
		{
			return new JsonValue
			{
				Kind = JsonKind.Array,
				Items = new List<JsonValue>(),
			};
		}

		public static JsonValue OfString(string value)
		{
			return new JsonValue { Kind = JsonKind.String, Text = value };
		}

		// ----------------------------------------------------------------
		// Parsing
		// ----------------------------------------------------------------

		public static JsonValue Parse(string json)
		{
			if (json == null)
				throw new StreamingManifestFormatException("Manifest JSON is null.");

			int pos = 0;

			JsonValue value = ParseValue(json, ref pos);

			SkipWhitespace(json, ref pos);

			if (pos != json.Length)
				throw Error("Unexpected trailing content", pos);

			return value;
		}

		private static JsonValue ParseValue(string json, ref int pos)
		{
			SkipWhitespace(json, ref pos);

			if (pos >= json.Length)
				throw Error("Unexpected end of document", pos);

			switch (json[pos])
			{
				case '{': return ParseObject(json, ref pos);
				case '[': return ParseArray(json, ref pos);
				case '"': return OfString(ParseString(json, ref pos));
				case 't': ExpectLiteral(json, ref pos, "true"); return new JsonValue { Kind = JsonKind.True };
				case 'f': ExpectLiteral(json, ref pos, "false"); return new JsonValue { Kind = JsonKind.False };
				case 'n': ExpectLiteral(json, ref pos, "null"); return new JsonValue { Kind = JsonKind.Null };
				default: return ParseNumber(json, ref pos);
			}
		}

		private static JsonValue ParseObject(string json, ref int pos)
		{
			pos++; // '{'

			JsonValue result = Object();

			SkipWhitespace(json, ref pos);

			if (pos < json.Length && json[pos] == '}')
			{
				pos++;
				return result;
			}

			while (true)
			{
				SkipWhitespace(json, ref pos);

				string key = ParseString(json, ref pos);

				SkipWhitespace(json, ref pos);

				Expect(json, ref pos, ':');

				JsonValue value = ParseValue(json, ref pos);

				result.Fields.Add(new KeyValuePair<string, JsonValue>(key, value));

				SkipWhitespace(json, ref pos);

				if (pos < json.Length && json[pos] == ',')
				{
					pos++;
					continue;
				}

				Expect(json, ref pos, '}');

				return result;
			}
		}

		private static JsonValue ParseArray(string json, ref int pos)
		{
			pos++; // '['

			JsonValue result = Array();

			SkipWhitespace(json, ref pos);

			if (pos < json.Length && json[pos] == ']')
			{
				pos++;
				return result;
			}

			while (true)
			{
				result.Items.Add(ParseValue(json, ref pos));

				SkipWhitespace(json, ref pos);

				if (pos < json.Length && json[pos] == ',')
				{
					pos++;
					continue;
				}

				Expect(json, ref pos, ']');

				return result;
			}
		}

		private static string ParseString(string json, ref int pos)
		{
			if (pos >= json.Length || json[pos] != '"')
				throw Error("Expected a string", pos);

			pos++; // opening quote

			var builder = new StringBuilder();

			while (true)
			{
				if (pos >= json.Length)
					throw Error("Unterminated string", pos);

				char c = json[pos++];

				if (c == '"')
					return builder.ToString();

				if (c == '\\')
				{
					if (pos >= json.Length)
						throw Error("Unterminated escape sequence", pos);

					char esc = json[pos++];

					switch (esc)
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
							if (pos + 4 > json.Length)
								throw Error("Truncated \\u escape", pos);

							builder.Append((char)int.Parse(
								json.Substring(pos, 4),
								NumberStyles.HexNumber,
								CultureInfo.InvariantCulture));

							pos += 4;
							break;
						default:
							throw Error("Invalid escape sequence '\\" + esc + "'", pos - 1);
					}
				}
				else
				{
					builder.Append(c);
				}
			}
		}

		private static JsonValue ParseNumber(string json, ref int pos)
		{
			int start = pos;

			while (pos < json.Length && IsNumberChar(json[pos]))
				pos++;

			if (pos == start)
				throw Error("Expected a value", pos);

			return new JsonValue
			{
				Kind = JsonKind.Number,
				Number = json.Substring(start, pos - start),
			};
		}

		private static bool IsNumberChar(char c)
		{
			return (c >= '0' && c <= '9')
				|| c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E';
		}

		private static void ExpectLiteral(string json, ref int pos, string literal)
		{
			if (pos + literal.Length > json.Length
				|| string.CompareOrdinal(json, pos, literal, 0, literal.Length) != 0)
			{
				throw Error("Expected '" + literal + "'", pos);
			}

			pos += literal.Length;
		}

		private static void Expect(string json, ref int pos, char c)
		{
			if (pos >= json.Length || json[pos] != c)
				throw Error("Expected '" + c + "'", pos);

			pos++;
		}

		private static void SkipWhitespace(string json, ref int pos)
		{
			while (pos < json.Length)
			{
				char c = json[pos];

				if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
					pos++;
				else
					break;
			}
		}

		private static StreamingManifestFormatException Error(string message, int pos)
		{
			return new StreamingManifestFormatException(message, pos);
		}

		// ----------------------------------------------------------------
		// Typed accessors (schema validation)
		// ----------------------------------------------------------------

		public JsonValue Field(string name)
		{
			if (Kind != JsonKind.Object)
				throw new StreamingManifestFormatException(
					$"Expected an object while looking for field '{name}'.");

			for (int i = 0; i < Fields.Count; i++)
				if (Fields[i].Key == name)
					return Fields[i].Value;

			throw new StreamingManifestFormatException(
				$"Missing required field '{name}'.");
		}

		public JsonValue OptionalField(string name)
		{
			if (Kind != JsonKind.Object)
				return null;

			for (int i = 0; i < Fields.Count; i++)
				if (Fields[i].Key == name)
					return Fields[i].Value;

			return null;
		}

		public string AsString()
		{
			if (Kind != JsonKind.String)
				throw new StreamingManifestFormatException("Expected a string.");

			return Text;
		}

		public string AsNullableString()
		{
			if (Kind == JsonKind.Null)
				return null;

			return AsString();
		}

		public int AsInt()
		{
			if (Kind != JsonKind.Number)
				throw new StreamingManifestFormatException("Expected an integer.");

			if (!int.TryParse(
				Number,
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out int result))
			{
				throw new StreamingManifestFormatException(
					$"Value '{Number}' is not a 32-bit integer.");
			}

			return result;
		}

		public long AsLong()
		{
			if (Kind != JsonKind.Number)
				throw new StreamingManifestFormatException("Expected an integer.");

			if (!long.TryParse(
				Number,
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out long result))
			{
				throw new StreamingManifestFormatException(
					$"Value '{Number}' is not a 64-bit integer.");
			}

			return result;
		}

		public float AsFloat()
		{
			if (Kind != JsonKind.Number)
				throw new StreamingManifestFormatException("Expected a number.");

			if (!float.TryParse(
				Number,
				NumberStyles.Float,
				CultureInfo.InvariantCulture,
				out float result))
			{
				throw new StreamingManifestFormatException(
					$"Value '{Number}' is not a number.");
			}

			return result;
		}
	}
}
