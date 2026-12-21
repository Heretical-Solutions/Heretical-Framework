using System;
using System.Collections.Generic;
using System.Globalization;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Node
{
	/// <summary>
	/// Compiles a <see cref="DiligentGraphDocument"/> into a
	/// <see cref="DiligentProgram"/>. Flow edges sequence statements (cycles =
	/// loops, allowed); data edges feed expression inputs (cycles = compile
	/// error). Node kinds map to the bytecode constructs they emit.
	/// </summary>
	public sealed class DiligentNodeCompiler
	{
		private readonly DiligentEnvironmentManifest manifest;

		private readonly int hostEventCount;

		// scratch slots (above locals; graphs use no locals besides variables)
		private const int RESULT = 0;
		private const int TMP = 1;
		private const int TMP1 = 2;
		private const int DATA_BASE = 4;

		public DiligentNodeCompiler(DiligentEnvironmentManifest manifest = null)
		{
			this.manifest = manifest ?? new DiligentEnvironmentManifest();

			this.hostEventCount = this.manifest.Events.Count;
		}

		public DiligentGraphCompileResult Compile(DiligentGraphDocument graph)
		{
			var errors = new List<DiligentGraphError>();

			var program = CompileInternal(graph, errors);

			if (errors.Count > 0 || program == null)
			{
				return new DiligentGraphCompileResult
				{
					Success = false,
					Errors = errors.ToArray()
				};
			}

			return new DiligentGraphCompileResult
			{
				Success = true,
				Program = program,
				Errors = new DiligentGraphError[0],
				Listing = DiligentScript.Bytecode.DiligentDisassembler.Disassemble(program)
			};
		}

		private DiligentProgram CompileInternal(
			DiligentGraphDocument graph,
			List<DiligentGraphError> errors)
		{
			if (graph == null)
			{
				errors.Add(new DiligentGraphError("NULL GRAPH"));

				return null;
			}

			ValidateDataAcyclic(graph, errors);

			if (errors.Count > 0)
				return null;

			var emitter = new GraphEmitter(graph, manifest, hostEventCount, errors);

			emitter.Emit();

			if (errors.Count > 0)
				return null;

			return emitter.Builder.Build();
		}

		/// <summary>Data edges must not form cycles (expression DAG). Flow
		/// cycles are loops and are legal.</summary>
		private void ValidateDataAcyclic(
			DiligentGraphDocument graph,
			List<DiligentGraphError> errors)
		{
			var adjacency = new Dictionary<string, List<string>>();

			foreach (var edge in graph.edges)
			{
				if (!edge.isData)
					continue;

				if (!adjacency.TryGetValue(edge.from, out var list))
				{
					list = new List<string>();

					adjacency[edge.from] = list;
				}

				list.Add(edge.to);
			}

			var state = new Dictionary<string, int>(); // 0=unvisited,1=in-stack,2=done

			foreach (var node in graph.nodes)
				Visit(node.id);

			void Visit(string nodeId)
			{
				if (state.TryGetValue(nodeId, out int s))
				{
					if (s == 1)
						errors.Add(new DiligentGraphError("DATA CYCLE DETECTED", nodeId));

					return;
				}

				state[nodeId] = 1;

				if (adjacency.TryGetValue(nodeId, out var next))
				{
					foreach (var n in next)
						Visit(n);
				}

				state[nodeId] = 2;
			}
		}

		#region Emitter

		private sealed class GraphEmitter
		{
			private readonly DiligentGraphDocument graph;

			private readonly DiligentEnvironmentManifest manifest;

			private readonly int hostEventCount;

			private readonly List<DiligentGraphError> errors;

			private readonly Dictionary<string, DiligentLabel> nodeLabels =
				new Dictionary<string, DiligentLabel>(StringComparer.Ordinal);

			private readonly Dictionary<string, int> variables =
				new Dictionary<string, int>(StringComparer.Ordinal);

			private readonly HashSet<string> emittedFlow = new HashSet<string>(StringComparer.Ordinal);

			private int nextVariableSlot = 16;

			public GraphEmitter(
				DiligentGraphDocument graph,
				DiligentEnvironmentManifest manifest,
				int hostEventCount,
				List<DiligentGraphError> errors)
			{
				this.graph = graph;

				this.manifest = manifest;

				this.hostEventCount = hostEventCount;

				this.errors = errors;

				Builder = new DiligentBytecodeBuilder(graph.id ?? "graph");
			}

			public DiligentBytecodeBuilder Builder { get; }

			public void Emit()
			{
				var entry = FindEntry();

				if (entry == null)
				{
					errors.Add(new DiligentGraphError("NO entry NODE"));

					return;
				}

				// Event handlers emit as separate sections; the entry flows to
				// the program's main body.
				foreach (var node in graph.nodes)
				{
					if (node.kind == DiligentNodeKind.EVENT)
						EmitEventHandler(node);
				}

				// Main body from the entry node's flow successor.
				var first = FlowSuccessors(entry.id, null);

				if (first.Count > 0)
					EmitFlowChain(first[0]);

				// A graph with `on` handlers is an event server: park the main
				// fiber so late signals still spawn handler fibers. Otherwise
				// the program just ends.
				if (HasEventHandlers())
				{
					var park = Builder.DefineLabel("park");

					Builder.MarkLabel(park);

					Builder.Emit(EDiligentOpcode.YIELD);

					Builder.EmitJump(EDiligentOpcode.JMP, park);
				}
				else
				{
					Builder.Emit(EDiligentOpcode.HALT);
				}
			}

			private bool HasEventHandlers()
			{
				foreach (var node in graph.nodes)
				{
					if (node.kind == DiligentNodeKind.EVENT)
						return true;
				}

				return false;
			}

			private DiligentGraphNode FindEntry()
			{
				foreach (var node in graph.nodes)
				{
					if (node.kind == DiligentNodeKind.ENTRY)
						return node;
				}

				return null;
			}

			private void EmitEventHandler(DiligentGraphNode eventNode)
			{
				int eventId = ResolveEvent(eventNode.eventName, eventNode);

				var handlerLabel = Builder.DefineLabel($"on_{eventNode.id}");

				var afterHandler = Builder.DefineLabel("after_" + eventNode.id);

				Builder.EmitLabelTarget(EDiligentOpcode.ON,
					DiligentOperand.Binding(eventId), handlerLabel, DiligentOperand.Inline(0));

				Builder.EmitJump(EDiligentOpcode.JMP, afterHandler);

				Builder.MarkLabel(handlerLabel);

				emittedFlow.Add(eventNode.id);

				var body = FlowSuccessors(eventNode.id, null);

				if (body.Count > 0)
					EmitFlowChain(body[0]);

				Builder.Emit(EDiligentOpcode.HALT);

				Builder.MarkLabel(afterHandler);
			}

			/// <summary>Walk a flow chain, emitting each node's construct once
			/// (flow cycles stop at already-emitted nodes → loops).</summary>
			private void EmitFlowChain(string startNodeId)
			{
				string current = startNodeId;

				while (current != null)
				{
					var node = graph.FindNode(current);

					if (node == null)
					{
						errors.Add(new DiligentGraphError("DANGLING FLOW EDGE", current));

						return;
					}

					if (emittedFlow.Contains(current))
					{
						// Loop-back: jump to the already-emitted node's label.
						Builder.EmitJump(EDiligentOpcode.JMP, GetNodeLabel(current));

						return;
					}

					emittedFlow.Add(current);

					Builder.MarkLabel(GetNodeLabel(current));

					switch (node.kind)
					{
						case DiligentNodeKind.BRANCH:
							EmitBranch(node);

							return; // branch forks; successors handled inside

						case DiligentNodeKind.LOOP:
							EmitLoop(node);

							return; // loop rejoins via its own back-edge

						case DiligentNodeKind.EMIT:
							EmitEmitNode(node);

							break;

						case DiligentNodeKind.WAIT:
							EmitWaitNode(node);

							break;

						case DiligentNodeKind.SET_VAR:
							EmitSetVar(node);

							break;

						case DiligentNodeKind.CALL:
							EmitCall(node, TMP);

							break;

						case DiligentNodeKind.LOG:
							EmitLog(node);

							break;

						case DiligentNodeKind.COMMENT:
							break;

						default:
							errors.Add(new DiligentGraphError(
								$"NODE KIND '{node.kind}' CANNOT BE A FLOW STATEMENT", node.id));

							return;
					}

					var next = FlowSuccessors(current, null);

					current = next.Count > 0 ? next[0] : null;
				}
			}

			private void EmitBranch(DiligentGraphNode node)
			{
				// data input 0 = condition; flow "true" / "false" ports
				EmitDataInput(node.id, 0, TMP, node);

				var falseLabel = Builder.DefineLabel("branch_false");
				var endLabel = Builder.DefineLabel("branch_end");

				Builder.EmitJump(EDiligentOpcode.JMPNIF, falseLabel, DiligentOperand.Slot(TMP));

				var trueNext = FlowSuccessors(node.id, "true");

				if (trueNext.Count > 0)
					EmitFlowChain(trueNext[0]);

				Builder.EmitJump(EDiligentOpcode.JMP, endLabel);

				Builder.MarkLabel(falseLabel);

				var falseNext = FlowSuccessors(node.id, "false");

				if (falseNext.Count > 0)
					EmitFlowChain(falseNext[0]);

				Builder.MarkLabel(endLabel);
			}

			private void EmitLoop(DiligentGraphNode node)
			{
				// data input 0 = condition; flow "body" / "done" ports; after
				// body, flow loops back to this node's label (condition re-check).
				var loopLabel = GetNodeLabel(node.id);

				EmitDataInput(node.id, 0, TMP, node);

				var doneLabel = Builder.DefineLabel("loop_done");

				Builder.EmitJump(EDiligentOpcode.JMPNIF, doneLabel, DiligentOperand.Slot(TMP));

				var bodyNext = FlowSuccessors(node.id, "body");

				if (bodyNext.Count > 0)
					EmitFlowChain(bodyNext[0]);

				// back-edge: re-evaluate condition
				Builder.EmitJump(EDiligentOpcode.JMP, loopLabel);

				Builder.MarkLabel(doneLabel);

				var doneNext = FlowSuccessors(node.id, "done");

				if (doneNext.Count > 0)
					EmitFlowChain(doneNext[0]);
			}

			private void EmitEmitNode(DiligentGraphNode node)
			{
				int eventId = ResolveEvent(node.eventName, node);

				int arity = DataInputCount(node.id);

				for (int a = 0; a < arity; a++)
					EmitDataInput(node.id, a, DATA_BASE + a, node);

				Builder.Emit(EDiligentOpcode.EMIT,
					DiligentOperand.Binding(eventId),
					DiligentOperand.Slot(DATA_BASE),
					DiligentOperand.Inline(arity));
			}

			private void EmitWaitNode(DiligentGraphNode node)
			{
				// seconds (float) → ms
				Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(TMP),
					DiligentOperand.Const(Builder.AddConstant(DiligentValue.FromFloat(node.number))));

				Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(TMP1),
					DiligentOperand.Const(Builder.AddConstant(DiligentValue.FromFloat(1000.0))));

				Builder.Emit(EDiligentOpcode.MUL, DiligentOperand.Slot(TMP), DiligentOperand.Slot(TMP), DiligentOperand.Slot(TMP1));

				Builder.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(TMP), DiligentOperand.Slot(TMP),
					DiligentOperand.Const(Builder.AddStringConstant("int")));

				Builder.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(TMP));
			}

			private void EmitSetVar(DiligentGraphNode node)
			{
				int slot = VariableSlot(node.variable);

				EmitDataInput(node.id, 0, slot, node);
			}

			private void EmitCall(DiligentGraphNode node, int dest)
			{
				if (!manifest.TryGetFunction(node.callTarget, out var hostFunction))
				{
					errors.Add(new DiligentGraphError($"UNKNOWN FUNCTION '{node.callTarget}'", node.id));

					return;
				}

				int arity = DataInputCount(node.id);

				for (int a = 0; a < arity; a++)
					EmitDataInput(node.id, a, DATA_BASE + a, node);

				var opcode = hostFunction.IsAsync ? EDiligentOpcode.CALLA : EDiligentOpcode.CALL;

				Builder.Emit(opcode,
					DiligentOperand.Slot(dest),
					DiligentOperand.Binding(hostFunction.Id),
					DiligentOperand.Slot(DATA_BASE));
			}

			private void EmitLog(DiligentGraphNode node)
			{
				if (DataInputCount(node.id) > 0)
				{
					EmitDataInput(node.id, 0, TMP, node);

					Builder.Emit(EDiligentOpcode.PRINT, DiligentOperand.Slot(TMP));
				}
				else
				{
					int msg = Builder.AddStringConstant(node.text ?? string.Empty);

					Builder.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(TMP), DiligentOperand.Const(msg));

					Builder.Emit(EDiligentOpcode.PRINT, DiligentOperand.Slot(TMP));
				}
			}

			/// <summary>Evaluate the data node feeding <paramref name="nodeId"/>'s
			/// <paramref name="inputIndex"/> input; the value lands in <paramref name="dest"/>.</summary>
			private void EmitDataInput(string nodeId, int inputIndex, int dest, DiligentGraphNode owner)
			{
				var sourceNode = FindDataSource(nodeId, inputIndex);

				if (sourceNode == null)
				{
					// unconnected input → Null
					Builder.Emit(EDiligentOpcode.LDNULL, DiligentOperand.Slot(dest));

					return;
				}

				EmitDataNode(sourceNode, dest);
			}

			private void EmitDataNode(DiligentGraphNode node, int dest)
			{
				switch (node.kind)
				{
					case DiligentNodeKind.LITERAL:
						EmitLiteral(node, dest);

						break;

					case DiligentNodeKind.GET_VAR:
						Builder.Emit(EDiligentOpcode.MOV,
							DiligentOperand.Slot(dest), DiligentOperand.Slot(VariableSlot(node.variable)));

						break;

					case DiligentNodeKind.BINARY:
					case DiligentNodeKind.COMPARE:
						EmitDataInput(node.id, 0, dest, node);
						EmitDataInput(node.id, 1, dest + 1, node);

						Builder.Emit(BinaryOpcode(node), DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(dest + 1));

						break;

					case DiligentNodeKind.UNARY:
						EmitDataInput(node.id, 0, dest, node);

						Builder.Emit(UnaryOpcode(node), DiligentOperand.Slot(dest), DiligentOperand.Slot(dest));

						break;

					case DiligentNodeKind.CALL:
						EmitCall(node, dest);

						break;

					case DiligentNodeKind.AWAIT_EVENT:
					{
						int eventId = ResolveEvent(node.eventName, node);

						Builder.Emit(EDiligentOpcode.AWAITEVT, DiligentOperand.Slot(dest), DiligentOperand.Binding(eventId));

						break;
					}

					default:
						errors.Add(new DiligentGraphError(
							$"NODE KIND '{node.kind}' CANNOT BE A DATA EXPRESSION", node.id));

						break;
				}
			}

			private void EmitLiteral(DiligentGraphNode node, int dest)
			{
				string text = node.text;

				if (text == null)
				{
					if (node.integer != 0)
					{
						Builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(dest), DiligentOperand.Inline((int)node.integer));
					}
					else if (node.number != 0.0)
					{
						Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
							DiligentOperand.Const(Builder.AddConstant(DiligentValue.FromFloat(node.number))));
					}
					else if (node.flag)
					{
						Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
							DiligentOperand.Const(Builder.AddConstant(DiligentValue.FromBool(true))));
					}
					else
					{
						Builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(dest), DiligentOperand.Inline(0));
					}

					return;
				}

				if (text.StartsWith("\""))
				{
					Builder.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(dest),
						DiligentOperand.Const(Builder.AddStringConstant(text.Trim('"'))));
				}
				else if (text == "true" || text == "false")
				{
					Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(Builder.AddConstant(DiligentValue.FromBool(text == "true"))));
				}
				else if (text.Contains(".") || text.EndsWith("f"))
				{
					Builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(Builder.AddConstant(
							DiligentValue.FromFloat(double.Parse(text.TrimEnd('f'), CultureInfo.InvariantCulture)))));
				}
				else
				{
					Builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(dest),
						DiligentOperand.Inline(int.Parse(text, CultureInfo.InvariantCulture)));
				}
			}

			private EDiligentOpcode BinaryOpcode(DiligentGraphNode node)
			{
				switch (node.op)
				{
					case "+": return EDiligentOpcode.ADD;
					case "-": return EDiligentOpcode.SUB;
					case "*": return EDiligentOpcode.MUL;
					case "/": return EDiligentOpcode.DIV;
					case "%": return EDiligentOpcode.MOD;
					case "==": return EDiligentOpcode.EQ;
					case "~=": return EDiligentOpcode.NEQ;
					case "<": return EDiligentOpcode.LT;
					case "<=": return EDiligentOpcode.LEQ;
					case ">": return EDiligentOpcode.GT;
					case ">=": return EDiligentOpcode.GEQ;
					case "and": return EDiligentOpcode.AND;
					case "or": return EDiligentOpcode.OR;
					default:
						errors.Add(new DiligentGraphError($"UNKNOWN BINARY OP '{node.op}'", node.id));

						return EDiligentOpcode.NOP;
				}
			}

			private EDiligentOpcode UnaryOpcode(DiligentGraphNode node)
			{
				switch (node.op)
				{
					case "-": return EDiligentOpcode.NEG;
					case "not": return EDiligentOpcode.NOT;
					default:
						errors.Add(new DiligentGraphError($"UNKNOWN UNARY OP '{node.op}'", node.id));

						return EDiligentOpcode.NOP;
				}
			}

			// data edges feed a node's inputs by port index
			private DiligentGraphNode FindDataSource(string nodeId, int inputIndex)
			{
				foreach (var edge in graph.edges)
				{
					if (edge.isData && edge.to == nodeId && edge.port == inputIndex.ToString())
						return graph.FindNode(edge.from);
				}

				return null;
			}

			private int DataInputCount(string nodeId)
			{
				int max = -1;

				foreach (var edge in graph.edges)
				{
					if (edge.isData && edge.to == nodeId
						&& int.TryParse(edge.port, out int index) && index > max)
					{
						max = index;
					}
				}

				return max + 1;
			}

			private List<string> FlowSuccessors(string nodeId, string port)
			{
				var result = new List<string>();

				foreach (var edge in graph.edges)
				{
					if (!edge.isData && edge.from == nodeId
						&& (port == null || edge.port == port))
					{
						result.Add(edge.to);
					}
				}

				return result;
			}

			private DiligentLabel GetNodeLabel(string nodeId)
			{
				if (!nodeLabels.TryGetValue(nodeId, out var label))
				{
					label = Builder.DefineLabel("n_" + nodeId);

					nodeLabels[nodeId] = label;
				}

				return label;
			}

			private int VariableSlot(string name)
			{
				if (!variables.TryGetValue(name, out int slot))
				{
					slot = nextVariableSlot++;

					variables[name] = slot;
				}

				return slot;
			}

			private int ResolveEvent(string eventName, DiligentGraphNode node)
			{
				if (manifest.TryGetEvent(eventName, out var hostEvent))
					return hostEvent.Id;

				errors.Add(new DiligentGraphError($"UNKNOWN EVENT '{eventName}'", node.id));

				return -1;
			}
		}

		#endregion
	}
}
