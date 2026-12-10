using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class TokenizerTests
	{
		private CommandTokenizer tokenizer;

		[SetUp]
		public void SetUp()
		{
			tokenizer = new CommandTokenizer();
		}

		[Test]
		public void Empty_ReturnsNoTokens()
		{
			Assert.AreEqual(0, tokenizer.Tokenize("").Length);
			Assert.AreEqual(0, tokenizer.Tokenize(null).Length);
			Assert.AreEqual(0, tokenizer.Tokenize("   ").Length);
		}

		[Test]
		public void PlainTokens_SplitOnWhitespace()
		{
			var t = tokenizer.Tokenize("a b c");

			Assert.AreEqual(3, t.Length);
			Assert.AreEqual("a", t[0].Text);
			Assert.AreEqual("b", t[1].Text);
			Assert.AreEqual("c", t[2].Text);
		}

		[Test]
		public void Spans_AreExact()
		{
			var t = tokenizer.Tokenize("spawn cube 5");

			Assert.AreEqual(0, t[0].Start);
			Assert.AreEqual(5, t[0].End);
			Assert.AreEqual(6, t[1].Start);
			Assert.AreEqual(10, t[1].End);
			Assert.AreEqual(11, t[2].Start);
			Assert.AreEqual(12, t[2].End);
		}

		[Test]
		public void RunsOfWhitespace_AndTabs_Collapsed()
		{
			var t = tokenizer.Tokenize("  a\t  b   ");

			Assert.AreEqual(2, t.Length);
			Assert.AreEqual("a", t[0].Text);
			Assert.AreEqual("b", t[1].Text);
		}

		[Test]
		public void QuotedToken_GroupsSpaces()
		{
			var t = tokenizer.Tokenize("spawn \"Red Cube\" 5");

			Assert.AreEqual(3, t.Length);
			Assert.AreEqual("spawn", t[0].Text);
			Assert.AreEqual("Red Cube", t[1].Text);
			Assert.IsTrue(t[1].WasQuoted);
			Assert.AreEqual("5", t[2].Text);
		}

		[Test]
		public void EmptyQuotes_ProduceEmptyToken()
		{
			var t = tokenizer.Tokenize("echo \"\"");

			Assert.AreEqual(2, t.Length);
			Assert.AreEqual("", t[1].Text);
			Assert.IsTrue(t[1].WasQuoted);
		}

		[Test]
		public void EscapedQuote_YieldsLiteralQuote()
		{
			var t = tokenizer.Tokenize("say \"a\\\"b\"");

			Assert.AreEqual(2, t.Length);
			Assert.AreEqual("a\"b", t[1].Text);
		}

		[Test]
		public void UnterminatedQuote_TreatedAsClosedAtEol()
		{
			var t = tokenizer.Tokenize("spawn \"Red");

			Assert.AreEqual(2, t.Length);
			Assert.AreEqual("Red", t[1].Text);
			Assert.IsTrue(t[1].WasQuoted);
		}

		[Test]
		public void RepeatedTokens_KeepDistinctSpans()
		{
			var t = tokenizer.Tokenize("go go go");

			Assert.AreEqual(3, t.Length);
			Assert.AreEqual(0, t[0].Start);
			Assert.AreEqual(3, t[1].Start);
			Assert.AreEqual(6, t[2].Start);
		}

		[Test]
		public void AdjacentQuotedAndUnquoted_Concatenate()
		{
			var t = tokenizer.Tokenize("ab\"cd\"ef");

			Assert.AreEqual(1, t.Length);
			Assert.AreEqual("abcdef", t[0].Text);
		}
	}
}
