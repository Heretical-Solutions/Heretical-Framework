using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Quote-aware command tokenizer. The single tokenizer shared by execution and
	/// autocomplete, so both always agree on how a line is parsed.
	/// Rules:
	/// - Whitespace (space/tab) delimits tokens unless inside a quoted region.
	/// - '"' toggles a quoted region; within it, whitespace is literal.
	/// - '\"' yields a literal quote character.
	/// - An unterminated quote is treated as closed at end of line (lenient).
	/// - Adjacent quoted and unquoted segments concatenate into a single token
	///   (e.g. ab"cd"ef -> "abcdef"), matching shell behaviour.
	/// </summary>
	public class CommandTokenizer
		: ICommandTokenizer
	{
		/// <inheritdoc/>
		public TokenSpan[] Tokenize(string commandLine)
		{
			if (string.IsNullOrEmpty(commandLine))
			{
				return new TokenSpan[0];
			}

			var tokens = new List<TokenSpan>();

			int length = commandLine.Length;

			int i = 0;

			while (i < length)
			{
				// Skip whitespace between tokens.
				while (i < length
					&& IsWhitespace(commandLine[i]))
				{
					i++;
				}

				if (i >= length)
				{
					break;
				}

				int tokenStart = i;

				bool wasQuoted = false;

				bool inQuotes = false;

				var sb = new StringBuilder();

				// Consume one token: a run of quoted / unquoted segments with no
				// unquoted whitespace between them.
				while (i < length)
				{
					char c = commandLine[i];

					if (c == '\\'
						&& i + 1 < length
						&& commandLine[i + 1] == '"')
					{
						sb.Append('"');

						i += 2;

						continue;
					}

					if (c == '"')
					{
						wasQuoted = true;

						inQuotes = !inQuotes;

						i++; // consume the quote itself; it is not part of the text

						continue;
					}

					if (!inQuotes
						&& IsWhitespace(c))
					{
						break; // end of token
					}

					sb.Append(c);

					i++;
				}

				// i is now at the delimiter (whitespace) or end of line.
				int tokenEnd = i;

				tokens.Add(new TokenSpan
				{
					Text = sb.ToString(),
					Start = tokenStart,
					End = tokenEnd,
					WasQuoted = wasQuoted,
				});
			}

			return tokens.ToArray();
		}

		private static bool IsWhitespace(char c)
		{
			return c == ' '
				|| c == '\t';
		}
	}
}
