using System;

namespace HereticalSolutions.Readline
{
	/// <summary>
	/// An engine-agnostic, mutable single-line text buffer with a cursor and
	/// GNU-Readline-style editing operations. This is the single source of truth
	/// for the console input line; the view layer translates key events into these
	/// operations and renders the resulting state.
	/// </summary>
	public interface ILineEditor
	{
		/// <summary>
		/// Gets the current text.
		/// </summary>
		string Text { get; }

		/// <summary>
		/// Gets the cursor position in <c>[0, Text.Length]</c>. The cursor sits between
		/// characters: 0 = before the first char, Length = after the last char.
		/// </summary>
		int CursorPosition { get; }

		/// <summary>
		/// Gets the text length.
		/// </summary>
		int Length { get; }

		// --- Mutation ---

		/// <summary>
		/// Inserts text at the cursor and advances the cursor past it.
		/// </summary>
		void InsertText(string text);

		/// <summary>
		/// Deletes the character before the cursor (Backspace).
		/// </summary>
		void DeleteCharBackward();

		/// <summary>
		/// Deletes the character at the cursor (Delete).
		/// </summary>
		void DeleteCharForward();

		/// <summary>
		/// Clears the entire line and resets the cursor (Ctrl+C).
		/// </summary>
		void Clear();

		/// <summary>
		/// Replaces the whole text and sets the cursor explicitly.
		/// Used by completion and history recall.
		/// </summary>
		void ReplaceText(string newText, int newCursorPosition);

		// --- Cursor movement ---

		/// <summary>Moves the cursor to the start of the line (Ctrl+A / Home).</summary>
		void MoveCursorToStart();

		/// <summary>Moves the cursor to the end of the line (Ctrl+E / End).</summary>
		void MoveCursorToEnd();

		/// <summary>Moves the cursor one character left (Ctrl+B / Left).</summary>
		void MoveCursorLeft();

		/// <summary>Moves the cursor one character right (Ctrl+F / Right).</summary>
		void MoveCursorRight();

		/// <summary>Moves the cursor to the start of the current/previous word (Alt+B / Ctrl+Left).</summary>
		void MoveCursorWordLeft();

		/// <summary>Moves the cursor to the end of the current/next word (Alt+F / Ctrl+Right).</summary>
		void MoveCursorWordRight();

		// --- Kill operations ---

		/// <summary>Deletes from the cursor to the end of the line (Ctrl+K).</summary>
		void KillToEnd();

		/// <summary>Deletes from the start of the line to the cursor (Ctrl+U).</summary>
		void KillToStart();

		/// <summary>Deletes the word before the cursor (Ctrl+W).</summary>
		void DeleteWordBackward();

		// --- State ---

		/// <summary>Captures a snapshot of the current state (for undo/redo).</summary>
		LineEditState CaptureState();

		/// <summary>Restores a previously captured state.</summary>
		void RestoreState(LineEditState state);

		/// <summary>
		/// Raised when the text or cursor actually changes (exactly once per effective op).
		/// </summary>
		event Action OnChanged;
	}
}
