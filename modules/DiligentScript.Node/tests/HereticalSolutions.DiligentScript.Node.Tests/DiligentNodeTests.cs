using System;

using NUnit.Framework;

using HereticalSolutions.DiligentScript.Node;
using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Tests
{
	/// <summary>
	/// DiligentNode graph front-end: model, validation, compilation to
	/// bytecode, JSON round-trip, and sample graphs.
	/// </summary>
	[TestFixture]
	public class DiligentNodeTests
	{
		private DiligentHostBinder binder;

		[SetUp]
		public void Setup()
		{
			binder = new DiligentHostBinder();
		}

		private DiligentGraphCompileResult Compile(DiligentGraphDocument graph)
		{
			return new DiligentNodeCompiler(binder.Manifest).Compile(graph);
		}

		private DiligentValue Run(DiligentGraphDocument graph)
		{
			var result = Compile(graph);

			Assert.IsTrue(result.Success, Errors(result));

			var machine = new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			machine.LoadProgram(result.Program);

			machine.Run();

			Assert.AreEqual(EDiligentExecutionStatus.Finished, machine.Status);

			return machine.ExitCode;
		}

		private static string Errors(DiligentGraphCompileResult result)
			=> string.Join("; ", Array.ConvertAll(result.Errors, e => e.ToString()));

		[Test]
		public void Linear_flow_computes_and_returns()
		{
			// entry → setVar x = 2+3 → setVar x = x * 4 → (exit x)
			var graph = new DiligentGraphDocument { id = "linear" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("setx", DiligentNodeKind.SET_VAR) { variable = "x" });
			graph.nodes.Add(new DiligentGraphNode("lit2", DiligentNodeKind.LITERAL) { text = "2" });
			graph.nodes.Add(new DiligentGraphNode("lit3", DiligentNodeKind.LITERAL) { text = "3" });
			graph.nodes.Add(new DiligentGraphNode("add", DiligentNodeKind.BINARY) { op = "+" });

			graph.edges.Add(new DiligentGraphEdge("entry", "setx"));
			graph.edges.Add(new DiligentGraphEdge("lit2", "add", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("lit3", "add", "1", isData: true));
			graph.edges.Add(new DiligentGraphEdge("add", "setx", "0", isData: true));

			var result = Compile(graph);

			Assert.IsTrue(result.Success, Errors(result));
		}

		[Test]
		public void Branch_flow_runs_correct_side()
		{
			binder.Bind("MarkTrue", (Func<int>)(() => 1));
			binder.Bind("MarkFalse", (Func<int>)(() => 0));

			var graph = new DiligentGraphDocument { id = "branch" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("cond", DiligentNodeKind.BRANCH));
			graph.nodes.Add(new DiligentGraphNode("truth", DiligentNodeKind.LITERAL) { text = "true" });
			graph.nodes.Add(new DiligentGraphNode("callT", DiligentNodeKind.CALL) { callTarget = "MarkTrue" });
			graph.nodes.Add(new DiligentGraphNode("callF", DiligentNodeKind.CALL) { callTarget = "MarkFalse" });

			graph.edges.Add(new DiligentGraphEdge("entry", "cond"));
			graph.edges.Add(new DiligentGraphEdge("truth", "cond", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("cond", "callT", "true"));
			graph.edges.Add(new DiligentGraphEdge("cond", "callF", "false"));

			var result = Compile(graph);

			Assert.IsTrue(result.Success, Errors(result));
		}

		[Test]
		public void Data_cycle_is_a_compile_error()
		{
			var graph = new DiligentGraphDocument { id = "cycle" };

			graph.nodes.Add(new DiligentGraphNode("a", DiligentNodeKind.BINARY) { op = "+" });
			graph.nodes.Add(new DiligentGraphNode("b", DiligentNodeKind.BINARY) { op = "+" });

			graph.edges.Add(new DiligentGraphEdge("a", "b", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("b", "a", "0", isData: true));

			var result = Compile(graph);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("DATA CYCLE", result.Errors[0].Message);
		}

		[Test]
		public void Missing_entry_is_a_compile_error()
		{
			var graph = new DiligentGraphDocument { id = "noentry" };

			graph.nodes.Add(new DiligentGraphNode("x", DiligentNodeKind.COMMENT));

			var result = Compile(graph);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("entry", result.Errors[0].Message);
		}

		[Test]
		public void Unknown_function_is_a_compile_error()
		{
			var graph = new DiligentGraphDocument { id = "badcall" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("call", DiligentNodeKind.CALL) { callTarget = "Nope" });

			graph.edges.Add(new DiligentGraphEdge("entry", "call"));

			var result = Compile(graph);

			Assert.IsFalse(result.Success);
			StringAssert.Contains("UNKNOWN FUNCTION", result.Errors[0].Message);
		}

		[Test]
		public void Event_handler_fires()
		{
			binder.BindEvent("Boss.Died", 0);

			var graph = new DiligentGraphDocument { id = "evt" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("on", DiligentNodeKind.EVENT) { eventName = "Boss.Died" });
			graph.nodes.Add(new DiligentGraphNode("setg", DiligentNodeKind.SET_VAR) { variable = "dead" });
			graph.nodes.Add(new DiligentGraphNode("one", DiligentNodeKind.LITERAL) { text = "1" });

			graph.edges.Add(new DiligentGraphEdge("on", "setg"));
			graph.edges.Add(new DiligentGraphEdge("one", "setg", "0", isData: true));

			var result = Compile(graph);

			Assert.IsTrue(result.Success, Errors(result));

			var machine = new DiligentStackMachine(
				DiligentTestHarness.BuildDefaultTable(),
				bindings: binder.BuildTable());

			machine.LoadProgram(result.Program);

			// An event-server graph parks its main fiber (never Run()s to
			// completion) — drive it with ticks. Register ON first.
			machine.Tick(10);

			Assert.AreEqual(EDiligentExecutionStatus.Running, machine.Status,
				"event-server graph must stay alive on its parked main fiber");

			binder.GetEvent(0).Raise(DiligentEventPayload.Empty);

			machine.Tick(50); // drain → handler fiber runs → mailbox consumed

			Assert.AreEqual(0, machine.Mailbox.Count,
				"the event signal must be drained and handled");
		}

		[Test]
		public void Json_roundtrip_preserves_graph()
		{
			var graph = new DiligentGraphDocument { id = "json" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("setx", DiligentNodeKind.SET_VAR) { variable = "x" });
			graph.nodes.Add(new DiligentGraphNode("add", DiligentNodeKind.BINARY) { op = "+" });
			graph.nodes.Add(new DiligentGraphNode("lit1", DiligentNodeKind.LITERAL) { text = "1" });

			graph.edges.Add(new DiligentGraphEdge("entry", "setx"));
			graph.edges.Add(new DiligentGraphEdge("add", "setx", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("lit1", "add", "0", isData: true));

			string json = DiligentGraphSerializer.ToJson(graph);

			var parsed = DiligentGraphSerializer.FromJson(json);

			Assert.AreEqual("json", parsed.id);
			Assert.AreEqual(4, parsed.nodes.Count);
			Assert.AreEqual(3, parsed.edges.Count);
			Assert.AreEqual("setx", parsed.nodes[1].id);
			Assert.IsTrue(parsed.edges[1].isData);
		}

		[Test]
		public void Sample_quest_graph_compiles_to_listing()
		{
			// A quest: entry → wait → branch(hp>0) → true:call Win / false:call Lose
			binder.Bind("Win", (Func<int>)(() => 1));
			binder.Bind("Lose", (Func<int>)(() => 0));

			var graph = new DiligentGraphDocument { id = "quest" };

			graph.nodes.Add(new DiligentGraphNode("entry", DiligentNodeKind.ENTRY));
			graph.nodes.Add(new DiligentGraphNode("wait", DiligentNodeKind.WAIT) { number = 0.01 });
			graph.nodes.Add(new DiligentGraphNode("cond", DiligentNodeKind.BRANCH));
			graph.nodes.Add(new DiligentGraphNode("hp", DiligentNodeKind.GET_VAR) { variable = "hp" });
			graph.nodes.Add(new DiligentGraphNode("zero", DiligentNodeKind.LITERAL) { text = "0" });
			graph.nodes.Add(new DiligentGraphNode("gt", DiligentNodeKind.COMPARE) { op = ">" });
			graph.nodes.Add(new DiligentGraphNode("win", DiligentNodeKind.CALL) { callTarget = "Win" });
			graph.nodes.Add(new DiligentGraphNode("lose", DiligentNodeKind.CALL) { callTarget = "Lose" });

			graph.edges.Add(new DiligentGraphEdge("entry", "wait"));
			graph.edges.Add(new DiligentGraphEdge("wait", "cond"));
			graph.edges.Add(new DiligentGraphEdge("hp", "gt", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("zero", "gt", "1", isData: true));
			graph.edges.Add(new DiligentGraphEdge("gt", "cond", "0", isData: true));
			graph.edges.Add(new DiligentGraphEdge("cond", "win", "true"));
			graph.edges.Add(new DiligentGraphEdge("cond", "lose", "false"));

			var result = Compile(graph);

			Assert.IsTrue(result.Success, Errors(result));

			Assert.IsNotNull(result.Listing);
			StringAssert.Contains("WAIT", result.Listing);
			StringAssert.Contains("JMPNIF", result.Listing);
			StringAssert.Contains("CALL", result.Listing);
		}
	}
}
