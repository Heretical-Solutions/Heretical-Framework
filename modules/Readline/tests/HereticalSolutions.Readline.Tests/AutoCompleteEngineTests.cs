using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class AutoCompleteEngineTests
	{
		private CommandRegistry registry;

		private AutoCompleteEngine engine;

		[SetUp]
		public void SetUp()
		{
			registry = new CommandRegistry();

			registry.RegisterCommand(new FakeConsoleCommand("framerate", new[] { "fps" }));

			registry.RegisterCommand(new FakeConsoleCommand("fragmentation", new[] { "frag" }));

			registry.RegisterCommand(new FakeConsoleCommand(
				"spawn",
				suggest: (i, p, prev) => i == 0
					? new[] { "cube", "sphere" }
					: new string[0]));

			engine = new AutoCompleteEngine(registry, new CommandTokenizer());
		}

		[Test]
		public void EmptyInput_ReturnsAllCommands()
		{
			var r = engine.GetSuggestions("", 0);

			Assert.GreaterOrEqual(r.Suggestions.Length, 3);
		}

		[Test]
		public void CommandName_PrefixMatch()
		{
			var r = engine.GetSuggestions("fra", 3);

			Assert.Contains("framerate", r.Suggestions);
			Assert.Contains("fragmentation", r.Suggestions);
			Assert.AreEqual("fra", r.PartialText);
		}

		[Test]
		public void ArgumentCompletion_UsesCommandSuggester()
		{
			var r = engine.GetSuggestions("spawn c", 7);

			Assert.Contains("cube", r.Suggestions);
			Assert.AreEqual("c", r.PartialText);
			Assert.AreEqual(6, r.StartPosition); // "c" begins right after "spawn "
			Assert.AreEqual(7, r.EndPosition);
		}

		[Test]
		public void TrailingSpace_StartsNewArgument_NotCommandName()
		{
			// "spawn " with cursor after the space should complete argument 0 of spawn,
			// NOT the command name (V1 bug).
			var r = engine.GetSuggestions("spawn ", 6);

			Assert.Contains("cube", r.Suggestions);
			Assert.Contains("sphere", r.Suggestions);
			Assert.AreEqual("", r.PartialText);
		}

		[Test]
		public void CommonPrefix_Computed()
		{
			var r = engine.GetSuggestions("fra", 3);

			Assert.AreEqual("fra", r.CommonPrefix);
		}

		[Test]
		public void Apply_FullCompletion_AppendsSpace()
		{
			engine.ApplySuggestion(
				"fragment",
				8,
				"fragmentation",
				out string newInput,
				out int newCursor);

			Assert.AreEqual("fragmentation ", newInput);
			Assert.AreEqual(14, newCursor);
		}

		[Test]
		public void Apply_CommonPrefix_NoTrailingSpace()
		{
			engine.ApplySuggestion(
				"fra",
				3,
				"frag",
				false,
				out string newInput,
				out int _);

			Assert.AreEqual("frag", newInput);
		}

		[Test]
		public void Apply_MidLine_ReplacesOnlyTargetSpan()
		{
			// Completing "go" in the middle when the same text repeats must not corrupt.
			engine.ApplySuggestion(
				"go go",
				2,
				"goto",
				false,
				out string newInput,
				out _);

			Assert.AreEqual("goto go", newInput);
		}

		[Test]
		public void Apply_SuggestionWithSpaces_IsQuoted()
		{
			engine.ApplySuggestion(
				"echo Red",
				8,
				"Red Cube",
				out string newInput,
				out _);

			Assert.AreEqual("echo \"Red Cube\" ", newInput);
		}

		[Test]
		public void ArgumentCompletion_QuotedArgs_PassedAsPreviousArgs()
		{
			string[] capturedPrev = null;

			registry.RegisterCommand(new FakeConsoleCommand(
				"say",
				suggest: (i, p, prev) =>
				{
					capturedPrev = prev;
					return new string[0];
				}));

			engine.GetSuggestions("say \"a b\" c d", 12);

			Assert.IsNotNull(capturedPrev);
			Assert.AreEqual(2, capturedPrev.Length);
			Assert.AreEqual("a b", capturedPrev[0]);
			Assert.AreEqual("c", capturedPrev[1]);
		}
	}
}
