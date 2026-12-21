using System;
using System.Text;

namespace HereticalSolutions.AssetPipeline.Remote
{
	/// <summary>
	/// Minimal strictly-escaping JSON writer/reader for the persisted remote
	/// cache index. The index format is versioned
	/// (<see cref="RemoteArchiveCacheStore.CurrentIndexVersion"/>) and the codec
	/// is deliberately self-contained: no external serialization dependency.
	///
	/// Writer: objects/arrays, string keys/values (escaped: quote, backslash and
	/// control characters as \uXXXX), longs, bools, null. Reader: the same subset
	/// with a depth cap; every other construct throws
	/// <see cref="RemoteCacheIndexException"/>.
	/// </summary>
	public static class RemoteCacheJson
	{
		private const int MaxDepth = 16;

		// ------------------------------------------------------------------
		// Writer
		// ------------------------------------------------------------------

		/// <summary>Appends an escaped, quoted JSON string to the builder.</summary>
		public static void WriteString(StringBuilder builder, string value)
		{
			builder.Append('"');

			if (value != null)
			{
				for (int i = 0; i < value.Length; i++)
				{
					char c = value[i];

					if (c == '"' || c == '\\')
					{
						builder.Append('\\');
						builder.Append(c);
					}
					else if (c < 0x20)
					{
						builder.Append("\\u");
						builder.Append(((int)c).ToString("x4"));
					}
					else
					{
						builder.Append(c);
					}
				}
			}

			builder.Append('"');
		}

		/// <summary>Reads a JSON value tree; throws on any malformed input.</summary>
		public static object ReadValue(string text)
		{
			if (text == null)
				throw new RemoteCacheIndexException("Cache index is null.");

			int position = 0;

			object value = ReadValue(text, ref position, 0);

			SkipWhitespace(text, ref position);

			if (position != text.Length)
				throw new RemoteCacheIndexException("Trailing characters after the root value.");

			return value;
		}

		private static object ReadValue(string text, ref int position, int depth)
		{
			if (depth > MaxDepth)
				throw new RemoteCacheIndexException("Cache index nesting exceeds the depth cap.");

			SkipWhitespace(text, ref position);

			if (position >= text.Length)
				throw new RemoteCacheIndexException("Unexpected end of cache index.");

			char c = text[position];

			switch (c)
			{
				case '{':
					return ReadObject(text, ref position, depth);

				case '[':
					return ReadArray(text, ref position, depth);

				case '"':
					return ReadString(text, ref position);

				case 't':
					Expect(text, ref position, "true");
					return true;

				case 'f':
					Expect(text, ref position, "false");
					return false;

				case 'n':
					Expect(text, ref position, "null");
					return null;

				default:
					return ReadNumber(text, ref position);
			}
		}

		private static object ReadObject(string text, ref int position, int depth)
		{
			var result = new System.Collections.Generic.Dictionary<string, object>(
				StringComparer.Ordinal);

			position++; // '{'

			SkipWhitespace(text, ref position);

			if (position < text.Length && text[position] == '}')
			{
				position++;
				return result;
			}

			while (true)
			{
				SkipWhitespace(text, ref position);

				if (position >= text.Length || text[position] != '"')
					throw new RemoteCacheIndexException("Expected an object key.");

				string key = ReadString(text, ref position);

				SkipWhitespace(text, ref position);

				if (position >= text.Length || text[position] != ':')
					throw new RemoteCacheIndexException("Expected ':' after object key '" + key + "'.");

				position++;

				result[key] = ReadValue(text, ref position, depth + 1);

				SkipWhitespace(text, ref position);

				if (position >= text.Length)
					throw new RemoteCacheIndexException("Unterminated object.");

				if (text[position] == ',')
				{
					position++;
					continue;
				}

				if (text[position] == '}')
				{
					position++;
					return result;
				}

				throw new RemoteCacheIndexException("Expected ',' or '}' in object.");
			}
		}

		private static object ReadArray(string text, ref int position, int depth)
		{
			var result = new System.Collections.Generic.List<object>();

			position++; // '['

			SkipWhitespace(text, ref position);

			if (position < text.Length && text[position] == ']')
			{
				position++;
				return result;
			}

			while (true)
			{
				result.Add(ReadValue(text, ref position, depth + 1));

				SkipWhitespace(text, ref position);

				if (position >= text.Length)
					throw new RemoteCacheIndexException("Unterminated array.");

				if (text[position] == ',')
				{
					position++;
					continue;
				}

				if (text[position] == ']')
				{
					position++;
					return result;
				}

				throw new RemoteCacheIndexException("Expected ',' or ']' in array.");
			}
		}

		private static string ReadString(string text, ref int position)
		{
			position++; // '"'

			var builder = new StringBuilder();

			while (true)
			{
				if (position >= text.Length)
					throw new RemoteCacheIndexException("Unterminated string.");

				char c = text[position++];

				if (c == '"')
					return builder.ToString();

				if (c != '\\')
				{
					builder.Append(c);
					continue;
				}

				if (position >= text.Length)
					throw new RemoteCacheIndexException("Unterminated escape sequence.");

				char escape = text[position++];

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
						if (position + 4 > text.Length)
							throw new RemoteCacheIndexException("Truncated \\u escape.");

						int code = 0;

						for (int i = 0; i < 4; i++)
						{
							char h = text[position++];

							code <<= 4;

							if (h >= '0' && h <= '9') code |= h - '0';
							else if (h >= 'a' && h <= 'f') code |= h - 'a' + 10;
							else if (h >= 'A' && h <= 'F') code |= h - 'A' + 10;
							else throw new RemoteCacheIndexException("Invalid hex digit in \\u escape.");
						}

						builder.Append((char)code);
						break;
					}

					default:
						throw new RemoteCacheIndexException("Unknown escape '\\" + escape + "'.");
				}
			}
		}

		private static object ReadNumber(string text, ref int position)
		{
			int start = position;

			if (position < text.Length && text[position] == '-')
				position++;

			while (position < text.Length && char.IsDigit(text[position]))
				position++;

			if (start == position || (position - start == 1 && text[start] == '-'))
				throw new RemoteCacheIndexException("Expected a number.");

			string token = text.Substring(start, position - start);

			long value;

			if (!long.TryParse(token, out value))
				throw new RemoteCacheIndexException("Number out of range: '" + token + "'.");

			return value;
		}

		private static void Expect(string text, ref int position, string literal)
		{
			if (position + literal.Length > text.Length
				|| string.CompareOrdinal(text, position, literal, 0, literal.Length) != 0)
			{
				throw new RemoteCacheIndexException("Expected '" + literal + "'.");
			}

			position += literal.Length;
		}

		private static void SkipWhitespace(string text, ref int position)
		{
			while (position < text.Length)
			{
				char c = text[position];

				if (c != ' ' && c != '\t' && c != '\r' && c != '\n')
					return;

				position++;
			}
		}
	}
}
