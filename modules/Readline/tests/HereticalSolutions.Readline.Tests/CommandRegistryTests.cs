using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class CommandRegistryTests
	{
		private CommandRegistry registry;

		[SetUp]
		public void SetUp()
		{
			registry = new CommandRegistry();
		}

		[Test]
		public void Lookup_ByNameAndAlias_CaseInsensitive()
		{
			registry.RegisterCommand(new FakeConsoleCommand("Framerate", new[] { "fps" }));

			Assert.IsTrue(registry.TryGetCommand("framerate", out _));
			Assert.IsTrue(registry.TryGetCommand("FRAMERATE", out _));
			Assert.IsTrue(registry.TryGetCommand("FPS", out _));
		}

		[Test]
		public void DuplicateRegistration_Overwrites()
		{
			registry.RegisterCommand(new FakeConsoleCommand("cmd"));
			registry.RegisterCommand(new FakeConsoleCommand("cmd"));

			int count = 0;

			foreach (var _ in registry.GetAllCommands())
			{
				count++;
			}

			Assert.AreEqual(1, count);
		}

		[Test]
		public void Unregister_ByName_RemovesAliasesToo()
		{
			registry.RegisterCommand(new FakeConsoleCommand("quit", new[] { "q", "exit" }));

			Assert.IsTrue(registry.UnregisterCommand("quit"));

			Assert.IsFalse(registry.TryGetCommand("q", out _));
			Assert.IsFalse(registry.TryGetCommand("exit", out _));
		}

		[Test]
		public void Unregister_ByAlias_RemovesCommand()
		{
			registry.RegisterCommand(new FakeConsoleCommand("quit", new[] { "q" }));

			Assert.IsTrue(registry.UnregisterCommand("q"));

			Assert.IsFalse(registry.TryGetCommand("quit", out _));
		}

		[Test]
		public void Suggestions_Empty_ReturnsAllSorted()
		{
			registry.RegisterCommand(new FakeConsoleCommand("zebra"));
			registry.RegisterCommand(new FakeConsoleCommand("apple"));

			var s = registry.GetCommandSuggestions("");

			Assert.AreEqual(2, s.Length);
			Assert.AreEqual("apple", s[0]);
			Assert.AreEqual("zebra", s[1]);
		}

		[Test]
		public void Suggestions_PrefixMatchesNamesAndAliases_Deduped()
		{
			registry.RegisterCommand(new FakeConsoleCommand("framerate", new[] { "fps" }));
			registry.RegisterCommand(new FakeConsoleCommand("fragmentation", new[] { "frag" }));

			var s = registry.GetCommandSuggestions("fr");

			// framerate, fragmentation, frag (alias). fps does not match "fr".
			Assert.Contains("framerate", s);
			Assert.Contains("fragmentation", s);
			Assert.Contains("frag", s);
			Assert.IsFalse(System.Array.Exists(s, x => x == "fps"));
		}

		[Test]
		public void Suggestions_PreservesCanonicalCasing()
		{
			registry.RegisterCommand(new FakeConsoleCommand("Framerate"));

			var s = registry.GetCommandSuggestions("fra");

			Assert.AreEqual("Framerate", s[0]);
		}
	}
}
