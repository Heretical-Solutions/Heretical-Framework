using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class CoreCommandTests
	{
		private DevConsole console;

		private IConsoleContext Context
		{
			get
			{
				// Drive commands through the console by executing them.
				// For direct context access we run a probe command.
				IConsoleContext captured = null;

				console.CommandRegistry.RegisterCommand(new FakeConsoleCommand(
					"__probe",
					execute: (a, c) => { captured = c; return ConsoleCommandResult.Ok(); }));

				console.ExecuteCommand("__probe");

				return captured;
			}
		}

		[SetUp]
		public void SetUp()
		{
			console = new DevConsole(100, 100);
		}

		[Test]
		public void Help_ListsAllCommands()
		{
			console.ExecuteCommand("help");

			var output = console.Output.Snapshot();

			bool sawHelp = false;
			bool sawEcho = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text.Contains("help")) sawHelp = true;
				if (output[i].Text.Contains("echo")) sawEcho = true;
			}

			Assert.IsTrue(sawHelp);
			Assert.IsTrue(sawEcho);
		}

		[Test]
		public void Help_SpecificCommand_ShowsUsage()
		{
			console.ExecuteCommand("help echo");

			var output = console.Output.Snapshot();

			bool sawUsage = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text.Contains("Usage")) sawUsage = true;
			}

			Assert.IsTrue(sawUsage);
		}

		[Test]
		public void Help_UnknownCommand_ReturnsError()
		{
			var result = console.ExecuteCommand("help nope");

			Assert.IsFalse(result.Success);
		}

		[Test]
		public void Echo_JoinsArgs()
		{
			console.ExecuteCommand("echo hello world");

			var output = console.Output.Snapshot();

			bool found = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text == "hello world") found = true;
			}

			Assert.IsTrue(found);
		}

		[Test]
		public void SetGet_RoundTrips()
		{
			console.ExecuteCommand("set name Bob");

			console.ExecuteCommand("get name");

			var output = console.Output.Snapshot();

			bool found = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text == "name = Bob") found = true;
			}

			Assert.IsTrue(found);
		}

		[Test]
		public void Get_Missing_ReturnsError()
		{
			var result = console.ExecuteCommand("get missing");

			Assert.IsFalse(result.Success);
		}

		[Test]
		public void Clear_EmptiesOutput()
		{
			console.ExecuteCommand("echo something");

			console.ExecuteCommand("clear");

			Assert.AreEqual(0, console.Output.Count);
		}

		[Test]
		public void History_ListsExecutedCommands()
		{
			console.ExecuteCommand("echo one");
			console.ExecuteCommand("echo two");

			console.ExecuteCommand("history");

			var output = console.Output.Snapshot();

			bool sawOne = false;
			bool sawTwo = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text.Contains("echo one")) sawOne = true;
				if (output[i].Text.Contains("echo two")) sawTwo = true;
			}

			Assert.IsTrue(sawOne);
			Assert.IsTrue(sawTwo);
		}

		[Test]
		public void History_SearchFilters()
		{
			console.ExecuteCommand("echo apple");
			console.ExecuteCommand("timescale 2");

			console.Output.Clear();

			console.ExecuteCommand("history apple");

			var output = console.Output.Snapshot();

			bool sawApple = false;
			bool sawTimescale = false;

			for (int i = 0; i < output.Count; i++)
			{
				// Only the listing lines (indented, numbered), not the "> history apple" echo.
				if (output[i].Type == ConsoleMessageType.Normal
					&& output[i].Text.Contains("echo apple"))
				{
					sawApple = true;
				}

				if (output[i].Text.Contains("timescale 2"))
				{
					sawTimescale = true;
				}
			}

			Assert.IsTrue(sawApple);
			Assert.IsFalse(sawTimescale);
		}

		[Test]
		public void Context_ExposesConsoleAndSettings()
		{
			var ctx = Context;

			Assert.AreSame(console, ctx.Console);
			Assert.IsNotNull(ctx.Settings);
			Assert.IsNotNull(ctx.Output);
		}
	}
}
