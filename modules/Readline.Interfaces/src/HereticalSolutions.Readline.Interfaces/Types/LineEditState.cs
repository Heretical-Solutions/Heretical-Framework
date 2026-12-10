namespace HereticalSolutions.Readline
{
	/// <summary>
	/// An immutable snapshot of a line editor's state (text + cursor).
	/// Reserved for undo/redo support.
	/// </summary>
	public struct LineEditState
	{
		public string Text;

		public int CursorPosition;
	}
}
