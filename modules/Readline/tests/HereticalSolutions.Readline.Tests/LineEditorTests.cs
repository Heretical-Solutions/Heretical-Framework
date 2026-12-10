using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class LineEditorTests
	{
		private LineEditor editor;

		[SetUp]
		public void SetUp()
		{
			editor = new LineEditor();
		}

		private void Type(string s)
		{
			editor.ReplaceText(s, s.Length);
		}

		[Test]
		public void Insert_AdvancesCursor()
		{
			editor.InsertText("abc");

			Assert.AreEqual("abc", editor.Text);
			Assert.AreEqual(3, editor.CursorPosition);
		}

		[Test]
		public void Insert_AtMiddle()
		{
			Type("ac");

			editor.MoveCursorLeft();

			editor.InsertText("b");

			Assert.AreEqual("abc", editor.Text);
			Assert.AreEqual(2, editor.CursorPosition);
		}

		[Test]
		public void Backspace_DeletesBeforeCursor()
		{
			Type("abc");

			editor.DeleteCharBackward();

			Assert.AreEqual("ab", editor.Text);
			Assert.AreEqual(2, editor.CursorPosition);
		}

		[Test]
		public void Backspace_AtStart_IsNoOp()
		{
			Type("abc");

			editor.MoveCursorToStart();

			editor.DeleteCharBackward();

			Assert.AreEqual("abc", editor.Text);
		}

		[Test]
		public void DeleteForward_AtCursor()
		{
			Type("abc");

			editor.MoveCursorToStart();

			editor.DeleteCharForward();

			Assert.AreEqual("bc", editor.Text);
			Assert.AreEqual(0, editor.CursorPosition);
		}

		[Test]
		public void CursorMovement_ClampsAtBoundaries()
		{
			Type("ab");

			editor.MoveCursorToStart();
			Assert.AreEqual(0, editor.CursorPosition);

			editor.MoveCursorLeft();
			Assert.AreEqual(0, editor.CursorPosition);

			editor.MoveCursorToEnd();
			Assert.AreEqual(2, editor.CursorPosition);

			editor.MoveCursorRight();
			Assert.AreEqual(2, editor.CursorPosition);
		}

		[Test]
		public void WordLeft_SkipsWhitespaceThenWord()
		{
			Type("echo hello world");

			editor.MoveCursorWordLeft();
			Assert.AreEqual(11, editor.CursorPosition); // start of "world"

			editor.MoveCursorWordLeft();
			Assert.AreEqual(5, editor.CursorPosition); // start of "hello"
		}

		[Test]
		public void WordRight_MovesToEndOfWord()
		{
			Type("echo hello");

			editor.MoveCursorToStart();

			editor.MoveCursorWordRight();
			Assert.AreEqual(4, editor.CursorPosition); // end of "echo"
		}

		[Test]
		public void KillToEnd_RemovesFromCursor()
		{
			Type("hello world");

			editor.ReplaceText(editor.Text, 5);

			editor.KillToEnd();

			Assert.AreEqual("hello", editor.Text);
		}

		[Test]
		public void KillToStart_RemovesBeforeCursor()
		{
			Type("hello world");

			editor.ReplaceText(editor.Text, 6);

			editor.KillToStart();

			Assert.AreEqual("world", editor.Text);
			Assert.AreEqual(0, editor.CursorPosition);
		}

		[Test]
		public void DeleteWordBackward_RemovesWord()
		{
			Type("echo hello world");

			editor.DeleteWordBackward();

			Assert.AreEqual("echo hello ", editor.Text);
		}

		[Test]
		public void DeleteWordBackward_SkipsTrailingSpaces()
		{
			Type("echo hello   ");

			editor.DeleteWordBackward();

			Assert.AreEqual("echo ", editor.Text);
		}

		[Test]
		public void Clear_ResetsAll()
		{
			Type("something");

			editor.Clear();

			Assert.AreEqual("", editor.Text);
			Assert.AreEqual(0, editor.CursorPosition);
		}

		[Test]
		public void ReplaceText_SetsTextAndCursor()
		{
			editor.ReplaceText("abc", 2);

			Assert.AreEqual("abc", editor.Text);
			Assert.AreEqual(2, editor.CursorPosition);
		}

		[Test]
		public void CursorInvariant_HoldsAfterEveryOp()
		{
			Type("a b c");

			editor.MoveCursorWordLeft();
			editor.KillToEnd();
			editor.InsertText("xyz");
			editor.DeleteWordBackward();
			editor.MoveCursorToStart();
			editor.DeleteCharForward();

			Assert.GreaterOrEqual(editor.CursorPosition, 0);
			Assert.LessOrEqual(editor.CursorPosition, editor.Length);
		}

		[Test]
		public void OnChanged_FiresPerEffectiveOp()
		{
			int count = 0;

			editor.OnChanged += () => count++;

			editor.InsertText("a"); // change
			editor.MoveCursorLeft(); // change
			editor.MoveCursorLeft(); // no-op at 0

			Assert.AreEqual(2, count);
		}

		[Test]
		public void CaptureAndRestore_RoundTrips()
		{
			Type("hello");

			var state = editor.CaptureState();

			editor.Clear();

			editor.RestoreState(state);

			Assert.AreEqual("hello", editor.Text);
			Assert.AreEqual(5, editor.CursorPosition);
		}
	}
}
