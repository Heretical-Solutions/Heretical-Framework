using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Autocomplete engine. A pure function from (input, cursor) to suggestions.
	/// Shares the same tokenizer as execution, and uses exact token spans so it never
	/// re-searches the raw string. Holds no UI/cycling state.
	/// </summary>
	public class AutoCompleteEngine
		: IAutoCompleteEngine
	{
		private readonly ICommandRegistry commandRegistry;

		private readonly ICommandTokenizer tokenizer;

		public AutoCompleteEngine(
			ICommandRegistry commandRegistry,
			ICommandTokenizer tokenizer)
		{
			this.commandRegistry =
				commandRegistry
				?? throw new ArgumentNullException(nameof(commandRegistry));

			this.tokenizer =
				tokenizer
				?? throw new ArgumentNullException(nameof(tokenizer));
		}

		/// <inheritdoc/>
		public AutoCompleteResult GetSuggestions(
			string currentInput,
			int cursorPosition)
		{
			if (string.IsNullOrEmpty(currentInput))
			{
				var all = commandRegistry.GetCommandSuggestions(string.Empty);

				return new AutoCompleteResult
				{
					Suggestions = all,
					PartialText = string.Empty,
					StartPosition = 0,
					EndPosition = 0,
					CommonPrefix = FindCommonPrefix(all),
				};
			}

			cursorPosition = Clamp(cursorPosition, 0, currentInput.Length);

			var tokens = tokenizer.Tokenize(currentInput);

			// Determine the completion target (token index + partial text + span).
			string partialText;

			int startPosition;

			int endPosition;

			// Default: cursor is past the last token (on whitespace after it): a NEW token.
			int tokenIndex = tokens.Length;

			for (int i = 0; i < tokens.Length; i++)
			{
				if (cursorPosition >= tokens[i].Start
					&& cursorPosition <= tokens[i].End)
				{
					tokenIndex = i;

					break;
				}
			}

			if (tokenIndex < tokens.Length)
			{
				partialText = tokens[tokenIndex].Text;

				startPosition = tokens[tokenIndex].Start;

				endPosition = tokens[tokenIndex].End;
			}
			else
			{
				partialText = string.Empty;

				startPosition = cursorPosition;

				endPosition = cursorPosition;
			}

			// Command-name completion.
			if (tokenIndex == 0)
			{
				var commandSuggestions =
					commandRegistry.GetCommandSuggestions(partialText);

				return new AutoCompleteResult
				{
					Suggestions = commandSuggestions,
					PartialText = partialText,
					StartPosition = startPosition,
					EndPosition = endPosition,
					CommonPrefix = FindCommonPrefix(commandSuggestions),
				};
			}

			// Argument completion.
			var commandName = tokens[0].Text;

			if (!commandRegistry.TryGetCommand(commandName, out var command))
			{
				return AutoCompleteResult.Empty;
			}

			int argIndex = tokenIndex - 1;

			var previousArgs = new string[argIndex];

			for (int i = 0; i < argIndex; i++)
			{
				previousArgs[i] = tokens[i + 1].Text;
			}

			var argSuggestions = command.GetAutocompleteSuggestions(
				argIndex,
				partialText,
				previousArgs) ?? new string[0];

			return new AutoCompleteResult
			{
				Suggestions = argSuggestions,
				PartialText = partialText,
				StartPosition = startPosition,
				EndPosition = endPosition,
				CommonPrefix = FindCommonPrefix(argSuggestions),
			};
		}

		/// <inheritdoc/>
		public bool ApplySuggestion(
			string currentInput,
			int cursorPosition,
			string suggestion,
			out string newInput,
			out int newCursorPosition)
		{
			return ApplySuggestion(
				currentInput,
				cursorPosition,
				suggestion,
				true,
				out newInput,
				out newCursorPosition);
		}

		/// <inheritdoc/>
		public bool ApplySuggestion(
			string currentInput,
			int cursorPosition,
			string suggestion,
			bool addTrailingSpace,
			out string newInput,
			out int newCursorPosition)
		{
			newInput = currentInput;

			newCursorPosition = cursorPosition;

			if (currentInput == null
				|| string.IsNullOrEmpty(suggestion))
			{
				return false;
			}

			cursorPosition = Clamp(cursorPosition, 0, currentInput.Length);

			// Recompute the completion target span to know what to replace and whether
			// the target was quoted.
			int startPosition;

			int endPosition;

			bool wasQuoted;

			ResolveTargetSpan(
				currentInput,
				cursorPosition,
				out startPosition,
				out endPosition,
				out wasQuoted);

			string insertion = BuildInsertion(suggestion, wasQuoted);

			newInput =
				currentInput.Substring(0, startPosition)
				+ insertion
				+ currentInput.Substring(endPosition);

			newCursorPosition = startPosition + insertion.Length;

			if (addTrailingSpace)
			{
				// Insert a space after the completed token if one isn't already there.
				if (newCursorPosition >= newInput.Length)
				{
					newInput += " ";
				}
				else if (newInput[newCursorPosition] != ' ')
				{
					newInput =
						newInput.Substring(0, newCursorPosition)
						+ " "
						+ newInput.Substring(newCursorPosition);
				}

				newCursorPosition++;
			}

			return true;
		}

		private void ResolveTargetSpan(
			string currentInput,
			int cursorPosition,
			out int startPosition,
			out int endPosition,
			out bool wasQuoted)
		{
			var tokens = tokenizer.Tokenize(currentInput);

			for (int i = 0; i < tokens.Length; i++)
			{
				if (cursorPosition >= tokens[i].Start
					&& cursorPosition <= tokens[i].End)
				{
					startPosition = tokens[i].Start;

					endPosition = tokens[i].End;

					wasQuoted = tokens[i].WasQuoted;

					return;
				}
			}

			// New token at the cursor.
			startPosition = cursorPosition;

			endPosition = cursorPosition;

			wasQuoted = false;
		}

		private static string BuildInsertion(string suggestion, bool wasQuoted)
		{
			bool needsQuotes =
				wasQuoted
				|| suggestion.IndexOf(' ') >= 0
				|| suggestion.IndexOf('\t') >= 0;

			if (!needsQuotes)
			{
				return suggestion;
			}

			return "\"" + suggestion.Replace("\"", "\\\"") + "\"";
		}

		private string FindCommonPrefix(string[] suggestions)
		{
			if (suggestions == null
				|| suggestions.Length == 0)
			{
				return string.Empty;
			}

			if (suggestions.Length == 1)
			{
				return suggestions[0];
			}

			var first = suggestions[0];

			int prefixLength = first.Length;

			for (int i = 1; i < suggestions.Length; i++)
			{
				var current = suggestions[i];

				int j = 0;

				while (j < prefixLength
					&& j < current.Length
					&& char.ToUpperInvariant(first[j]) == char.ToUpperInvariant(current[j]))
				{
					j++;
				}

				prefixLength = j;

				if (prefixLength == 0)
				{
					break;
				}
			}

			return prefixLength > 0
				? first.Substring(0, prefixLength)
				: string.Empty;
		}

		private static int Clamp(int value, int min, int max)
		{
			if (value < min)
			{
				return min;
			}

			if (value > max)
			{
				return max;
			}

			return value;
		}
	}
}
