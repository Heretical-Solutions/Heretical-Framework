using NUnit.Framework;

namespace HereticalSolutions.Readline.Tests
{
	[TestFixture]
	public class DevConsoleTests
	{
		private DevConsole console;

		[SetUp]
		public void SetUp()
		{
			console = new DevConsole(10, 10);
		}

		[Test]
		public void UnknownCommand_ReturnsError_AndAppendsMessage()
		{
			var result = console.ExecuteCommand("doesnotexist");

			Assert.IsFalse(result.Success);

			var output = console.Output.Snapshot();

			// command echo + error message
			Assert.GreaterOrEqual(output.Count, 2);
		}

		[Test]
		public void Execute_RoutesTokenizedArgs()
		{
			string[] captured = null;

			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand(
				"run",
				execute: (args, ctx) =>
				{
					captured = args;
					return ConsoleCommandResult.Ok();
				}));

			console.ExecuteCommand("run \"a b\" c");

			Assert.AreEqual(2, captured.Length);
			Assert.AreEqual("a b", captured[0]);
			Assert.AreEqual("c", captured[1]);
		}

		[Test]
		public void Execute_AddsToHistory()
		{
			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand("run"));

			console.ExecuteCommand("run");

			Assert.AreEqual(1, console.History.Count);
		}

		[Test]
		public void CommandException_IsCaught_AndSurfaced()
		{
			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand(
				"boom",
				execute: (a, c) => throw new System.Exception("kablam")));

			var result = console.ExecuteCommand("boom");

			Assert.IsFalse(result.Success);
			StringAssert.Contains("kablam", result.Message);
		}

		[Test]
		public void ResultMessage_IsAppended()
		{
			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand(
				"say",
				execute: (a, c) => ConsoleCommandResult.Ok("hello there")));

			console.ExecuteCommand("say");

			var output = console.Output.Snapshot();

			bool found = false;

			for (int i = 0; i < output.Count; i++)
			{
				if (output[i].Text == "hello there")
				{
					found = true;
				}
			}

			Assert.IsTrue(found);
		}

		[Test]
		public void OutputCapacity_Respected_AndEventsRaised()
		{
			int appended = 0;

			console.Output.OnMessageAppended += _ => appended++;

			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand(
				"echo2",
				execute: (a, c) => { c.WriteLine("line"); return ConsoleCommandResult.Ok(); }));

			for (int i = 0; i < 20; i++)
			{
				console.ExecuteCommand("echo2");
			}

			Assert.LessOrEqual(console.Output.Count, 10);
			Assert.AreEqual(40, appended); // 2 messages per execution
		}

		[Test]
		public void VisibilityTransitions_RaiseEvent()
		{
			int raised = 0;

			console.OnVisibilityChanged += _ => raised++;

			console.Show();
			console.Show(); // no transition
			console.Hide();
			console.Toggle();

			Assert.AreEqual(3, raised);
		}

		[Test]
		public void OnCommandExecuted_Raised()
		{
			string executed = null;

			console.OnCommandExecuted += l => executed = l;

			console.CommandRegistry.RegisterCommand(new FakeConsoleCommand("run"));

			console.ExecuteCommand("run");

			Assert.AreEqual("run", executed);
		}

		[Test]
		public void EmptyCommand_ReturnsError()
		{
			Assert.IsFalse(console.ExecuteCommand("   ").Success);
			Assert.IsFalse(console.ExecuteCommand("").Success);
		}
	}
}
