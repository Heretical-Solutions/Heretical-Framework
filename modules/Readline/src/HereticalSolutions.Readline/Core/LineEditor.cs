using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// Engine-agnostic single-line text editor with GNU-Readline-style operations.
	/// Single source of truth for the console input line.
	/// </summary>
	public class LineEditor
		: ILineEditor
	{
		private string text = string.Empty;

		private int cursorPosition;

		/// <inheritdoc/>
		public string Text => text;

		/// <inheritdoc/>
		public int CursorPosition => cursorPosition;

		/// <inheritdoc/>
		public int Length => text.Length;

		/// <inheritdoc/>
		public event Action OnChanged;

		// --- Mutation ---

		/// <inheritdoc/>
		public void InsertText(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				return;
			}

			text = text.Insert(cursorPosition, value);

			cursorPosition += value.Length;

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void DeleteCharBackward()
		{
			if (cursorPosition <= 0)
			{
				return;
			}

			text = text.Remove(cursorPosition - 1, 1);

			cursorPosition--;

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void DeleteCharForward()
		{
			if (cursorPosition >= text.Length)
			{
				return;
			}

			text = text.Remove(cursorPosition, 1);

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void Clear()
		{
			if (text.Length == 0
				&& cursorPosition == 0)
			{
				return;
			}

			text = string.Empty;

			cursorPosition = 0;

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void ReplaceText(string newText, int newCursorPosition)
		{
			newText = newText ?? string.Empty;

			newCursorPosition = Clamp(newCursorPosition, 0, newText.Length);

			if (text == newText
				&& cursorPosition == newCursorPosition)
			{
				return;
			}

			text = newText;

			cursorPosition = newCursorPosition;

			NotifyChanged();
		}

		// --- Cursor movement ---

		/// <inheritdoc/>
		public void MoveCursorToStart()
		{
			SetCursor(0);
		}

		/// <inheritdoc/>
		public void MoveCursorToEnd()
		{
			SetCursor(text.Length);
		}

		/// <inheritdoc/>
		public void MoveCursorLeft()
		{
			SetCursor(cursorPosition - 1);
		}

		/// <inheritdoc/>
		public void MoveCursorRight()
		{
			SetCursor(cursorPosition + 1);
		}

		/// <inheritdoc/>
		public void MoveCursorWordLeft()
		{
			SetCursor(WordLeftPosition());
		}

		/// <inheritdoc/>
		public void MoveCursorWordRight()
		{
			SetCursor(WordRightPosition());
		}

		// --- Kill operations ---

		/// <inheritdoc/>
		public void KillToEnd()
		{
			if (cursorPosition >= text.Length)
			{
				return;
			}

			text = text.Substring(0, cursorPosition);

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void KillToStart()
		{
			if (cursorPosition <= 0)
			{
				return;
			}

			text = text.Substring(cursorPosition);

			cursorPosition = 0;

			NotifyChanged();
		}

		/// <inheritdoc/>
		public void DeleteWordBackward()
		{
			if (cursorPosition <= 0)
			{
				return;
			}

			int wordStart = WordLeftPosition();

			if (wordStart >= cursorPosition)
			{
				return;
			}

			text = text.Remove(wordStart, cursorPosition - wordStart);

			cursorPosition = wordStart;

			NotifyChanged();
		}

		// --- State ---

		/// <inheritdoc/>
		public LineEditState CaptureState()
		{
			return new LineEditState
			{
				Text = text,
				CursorPosition = cursorPosition,
			};
		}

		/// <inheritdoc/>
		public void RestoreState(LineEditState state)
		{
			ReplaceText(state.Text, state.CursorPosition);
		}

		// --- Internals ---

		private int WordLeftPosition()
		{
			int i = cursorPosition;

			// Skip whitespace to the left.
			while (i > 0
				&& IsWhitespace(text[i - 1]))
			{
				i--;
			}

			// Skip word characters to the left.
			while (i > 0
				&& !IsWhitespace(text[i - 1]))
			{
				i--;
			}

			return i;
		}

		private int WordRightPosition()
		{
			int i = cursorPosition;

			int length = text.Length;

			// Skip whitespace to the right.
			while (i < length
				&& IsWhitespace(text[i]))
			{
				i++;
			}

			// Skip word characters to the right.
			while (i < length
				&& !IsWhitespace(text[i]))
			{
				i++;
			}

			return i;
		}

		private void SetCursor(int position)
		{
			int clamped = Clamp(position, 0, text.Length);

			if (clamped == cursorPosition)
			{
				return;
			}

			cursorPosition = clamped;

			NotifyChanged();
		}

		private static bool IsWhitespace(char c)
		{
			return char.IsWhiteSpace(c);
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

		private void NotifyChanged()
		{
			OnChanged?.Invoke();
		}
	}
}
