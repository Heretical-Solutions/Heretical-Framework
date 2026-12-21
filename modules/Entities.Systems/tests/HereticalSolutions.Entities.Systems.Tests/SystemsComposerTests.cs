using System.Collections.Generic;
using System.Threading;

using NUnit.Framework;

using HereticalSolutions.Entities.Systems;

namespace HereticalSolutions.Entities.Systems.Tests
{
	public class TestContext
	{
		public List<string> Order = new List<string>();
	}

	internal class NamedSystem : ISystem<TestContext>
	{
		private readonly string id;
		private readonly bool throws;

		public NamedSystem(string id, bool throws = false)
		{
			this.id = id;
			this.throws = throws;
		}

		public void Tick(TestContext context)
		{
			context.Order.Add(id);

			if (throws)
				throw new System.InvalidOperationException(id);
		}
	}

	/// <summary>
	/// SystemsComposer behaviour (SY1–SY5): stage ordering, exception guard,
	/// context flow, fixed-timestep accumulation.
	/// </summary>
	public class SystemsComposerTests
	{
		[Test]
		public void SY1_Stages_ExecuteInDeclaredOrder()
		{
			var composer = new SystemsComposer<TestContext> { Context = new TestContext() };

			composer
				.AddStage("Input").AddSystem("Input", "input", new NamedSystem("input"))
				.AddStage("Simulation").AddSystem("Simulation", "sim", new NamedSystem("sim"))
				.AddStage("Presentation").AddSystem("Presentation", "present", new NamedSystem("present"));

			var tick = composer.Compile();
			tick(CancellationToken.None);

			CollectionAssert.AreEqual(
				new[] { "input", "sim", "present" },
				composer.Context.Order);
		}

		[Test]
		public void SY2_ThrowingSystem_DoesNotAbortTheFrame()
		{
			var composer = new SystemsComposer<TestContext> { Context = new TestContext() };

			string reported = null;
			composer.OnSystemError = (name, _) => reported = name;

			composer
				.AddStage("Sim")
				.AddSystem("Sim", "bad", new NamedSystem("bad", throws: true))
				.AddSystem("Sim", "good", new NamedSystem("good"));

			composer.Compile()(CancellationToken.None);

			Assert.AreEqual("bad", reported, "Failure must be reported");
			CollectionAssert.Contains(composer.Context.Order, "good",
				"Subsequent systems must still run");
		}

		[Test]
		public void SY3_CompiledGraph_IsReRunnable()
		{
			var composer = new SystemsComposer<TestContext> { Context = new TestContext() };
			composer.AddStage("Sim").AddSystem("Sim", "s", new NamedSystem("s"));

			var tick = composer.Compile();
			tick(CancellationToken.None);
			tick(CancellationToken.None);

			Assert.AreEqual(2, composer.Context.Order.Count);
		}

		[Test]
		public void SY4_FrameLoop_FixedGraphAccumulates()
		{
			int fixedTicks = 0;
			int variableTicks = 0;

			var fixedComposer = new SystemsComposer<TestContext> { Context = new TestContext() };
			// Use a counting system via guard-friendly wrapper.
			var counter = new CountingSystem(() => fixedTicks++);
			fixedComposer.AddStage("Fixed").AddSystem("Fixed", "count", counter);

			var variableComposer = new SystemsComposer<TestContext> { Context = new TestContext() };
			variableComposer.AddStage("Var").AddSystem("Var", "count", new CountingSystem(() => variableTicks++));

			var loop = new FrameLoop(
				variableComposer.Compile(),
				fixedComposer.Compile(),
				fixedDeltaTime: 0.1f);

			loop.Tick(0.35f);

			Assert.AreEqual(3, fixedTicks, "0.35s at 0.1 fixed step = 3 ticks");
			Assert.AreEqual(1, variableTicks);
		}

		[Test]
		public void SY5_Cancellation_StopsExecution()
		{
			var composer = new SystemsComposer<TestContext> { Context = new TestContext() };
			composer.AddStage("Sim")
				.AddSystem("Sim", "a", new NamedSystem("a"))
				.AddSystem("Sim", "b", new NamedSystem("b"));

			var cts = new CancellationTokenSource();
			cts.Cancel();

			Assert.Throws<System.OperationCanceledException>(
				() => composer.Compile()(cts.Token));
		}

		private class CountingSystem : ISystem<TestContext>
		{
			private readonly System.Action action;

			public CountingSystem(System.Action action) => this.action = action;

			public void Tick(TestContext context) => action();
		}
	}
}
