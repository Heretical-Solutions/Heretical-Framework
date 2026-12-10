using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Logging.Enrichment;

using NUnit.Framework;

namespace HereticalSolutions.TextEnrichers.Tests
{
	[TestFixture]
	public class TextEnricherTests
	{
		[Test]
		public void Say_DefaultCow_RendersSpeechBubbleAndTrailingNewline()
		{
			var cow = new Cowsay();

			string result = cow.Say("Moo!");

			Assert.AreEqual(
				" ______\n< Moo! >\n ------\n        \\   ^__^\n         \\  (oo)\\_______\n            (__)\\       )\\/\\\n                ||----w |\n                ||     ||\n",
				result);
		}

		[Test]
		public void Say_ThoughtStyle_UsesParenthesesAndThoughtTail()
		{
			var cow = new Cowsay("  X", 0, 0)
			{
				BubbleStyle = EBubbleStyle.THINK,
			};

			string result = cow.Say("Think");

			StringAssert.Contains("( Think )", result);
			StringAssert.Contains("o", result);
			StringAssert.DoesNotContain("< Think >", result);
			StringAssert.EndsWith("\n", result);
		}

		[Test]
		public void Say_LongText_WrapsWordsAndSplitsLongWords()
		{
			var cow = new Cowsay(string.Empty, 0, 0)
			{
				BubbleWidth = 5,
				BubblePadding = string.Empty,
			};

			string result = cow.Say("one two abcdefgh");

			StringAssert.Contains("<one  >", result);
			StringAssert.Contains("<two  >", result);
			StringAssert.Contains("<abcde>", result);
			StringAssert.Contains("<fgh  >", result);
		}

		[Test]
		public void Say_ExplicitLineBreaksAndTrailingBreaks_AreHandledVerbatim()
		{
			var cow = new Cowsay(string.Empty, 0, 0)
			{
				BubblePadding = string.Empty,
			};

			string result = cow.Say("first\r\nsecond\r\n\n");

			StringAssert.Contains("<first >", result);
			StringAssert.Contains("<second>", result);
			Assert.AreEqual(4, result.Split('\n').Length - 1);
		}

		[Test]
		public void SetImage_SubstitutionsPivotAndTailOverride_AreApplied()
		{
			var cow = new Cowsay("  {eyes} {name}\n  body", 2, 0)
			{
				Eyes = "xx",
				SpeechTail = string.Empty,
			};
			cow.Substitutions["{name}"] = "cat";

			string result = cow.Say("Moo");

			StringAssert.Contains("xx cat", result);
			StringAssert.Contains("  body", result);
			StringAssert.DoesNotContain("\\___|", result);
			Assert.AreEqual("  {eyes} {name}\n  body", cow.Image);
			Assert.AreEqual(2, cow.PivotX);
			Assert.AreEqual(0, cow.PivotY);
		}

		[Test]
		public void Clone_IsIndependent()
		{
			var original = new Cowsay();
			original.Substitutions["{name}"] = "cow";
			var clone = original.Clone();

			clone.Eyes = "xx";
			clone.Substitutions["{name}"] = "cat";
			clone.BubbleStyle = EBubbleStyle.THINK;

			Assert.AreNotSame(original, clone);
			Assert.AreEqual("oo", original.Eyes);
			Assert.AreEqual("cow", original.Substitutions["{name}"]);
			Assert.AreEqual(EBubbleStyle.SAY, original.BubbleStyle);
			Assert.AreEqual("xx", clone.Eyes);
			Assert.AreEqual("cat", clone.Substitutions["{name}"]);
			Assert.AreEqual(clone.Say("Moo"), clone.Clone().Say("Moo"));
		}

		[Test]
		public void LogEnricher_UsesSeverityAppearanceAndTrimsTrailingNewline()
		{
			var cow = new Cowsay();
			var deadCow = cow.Clone();
			deadCow.Eyes = "xx";
			var enricher = new CowsayLogEnricher(cow)
				.SetAppearance(ESeverity.ERROR, deadCow);
			var error = new TestLogEntry
			{
				Severity = ESeverity.ERROR,
				Message = "failure",
			};
			var empty = new TestLogEntry { Message = string.Empty };

			enricher.Enrich(error);
			enricher.Enrich(empty);

			StringAssert.Contains("(xx)", error.Message);
			Assert.IsFalse(error.Message.EndsWith("\n"));
			Assert.AreEqual(string.Empty, empty.Message);
			Assert.AreSame(cow, enricher.DefaultCowsay);
		}

		[Test]
		public void NullArguments_ThrowArgumentNullException()
		{
			var cow = new Cowsay();

			Assert.Throws<ArgumentNullException>(() => cow.SetImage(null, 0, 0));
			Assert.Throws<ArgumentNullException>(() => cow.Say(null));
		}
	}
}
