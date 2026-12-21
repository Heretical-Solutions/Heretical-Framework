using System;
using System.Collections.Generic;
using System.Globalization;

using Antlr4.Runtime;
using Antlr4.Runtime.Tree;

using HereticalSolutions.DiligentScript.VM;

namespace HereticalSolutions.DiligentScript.Lang
{
	/// <summary>
	/// Walks the ANTLR parse tree and emits bytecode. Slot-allocates locals,
	/// checks symbols against the environment manifest + declared scopes,
	/// lowers async/await, on/emit, shapes, and process built-ins.
	/// Hard errors throw <see cref="DiligentCompileException"/> with line/column.
	/// </summary>
	internal sealed class DiligentLangEmitter
	{
		private readonly DiligentBytecodeBuilder builder;

		private readonly DiligentEnvironmentManifest manifest;

		private readonly int hostEventCount;

		private readonly Dictionary<string, int> localEvents =
			new Dictionary<string, int>(StringComparer.Ordinal);

		private readonly Dictionary<string, int> shapes =
			new Dictionary<string, int>(StringComparer.Ordinal);

		private readonly Dictionary<string, FunctionEntry> functions =
			new Dictionary<string, FunctionEntry>(StringComparer.Ordinal);

		private DiligentLangScope scope;

		private bool insideAsync;

		private int functionDepth; // 0 = top-level program body (the main fiber)

		public DiligentLangEmitter(
			string programName,
			DiligentEnvironmentManifest manifest,
			int hostEventCount,
			List<DiligentCompileError> errors)
		{
			builder = new DiligentBytecodeBuilder(programName);

			this.manifest = manifest;

			this.hostEventCount = hostEventCount;

			scope = NewFunctionScope();
		}

		public DiligentBytecodeBuilder Builder => builder;

		private sealed class FunctionEntry
		{
			public DiligentLabel Label;
			public int Arity;
			public bool IsAsync;
		}

		// Expression temporaries and call args live in a scratch region that
		// sits ABOVE the function's parameters (params occupy slots 0..arity-1,
		// matching the SCALL/FSPAWN arg-copy ABI) and below the locals.
		//
		//   [0 .. arity-1]            parameters (callee args land here)
		//   [arity .. arity+SCRATCH)  scratch (RESULT, TMP*, ARGS)
		//   [arity+SCRATCH ..]        locals
		private int scratchBase = 0;

		private const int SCRATCH_COUNT = 16;

		private int RESULT => scratchBase + 0;
		private int TMP0 => scratchBase + 1;
		private int TMP1 => scratchBase + 2;
		private int TMP2 => scratchBase + 3;
		private int ARGS_BASE => scratchBase + 5;

		// RHS temporaries of binary operators live here (scratchBase + TEMP_BASE
		// + depth), so nested subexpressions use progressively deeper scratch
		// slots and never touch locals or each other.
		private const int TEMP_BASE = 6;

		private int FirstLocalSlot => scratchBase + SCRATCH_COUNT;

		private int TempFor(int depth) => scratchBase + TEMP_BASE + depth;

		private DiligentLangScope NewFunctionScope() => new DiligentLangScope(firstSlot: FirstLocalSlot);

		#region Program

		public void EmitProgram(DiligentLangParser.ProgramContext program)
		{
			foreach (var statement in program.statement())
				HoistDeclaration(statement);

			foreach (var statement in program.statement())
				EmitStatement(statement);

			builder.Emit(EDiligentOpcode.HALT);
		}

		private void HoistDeclaration(DiligentLangParser.StatementContext statement)
		{
			if (statement.functionDecl() != null)
				DeclareFunction(statement.functionDecl());

			if (statement.eventDecl() != null)
				DeclareEvents(statement.eventDecl());

			if (statement.objectDecl() != null)
				DeclareShape(statement.objectDecl());
		}

		private void EmitStatement(DiligentLangParser.StatementContext s)
		{
			if (s.localDecl() != null) { EmitLocalDecl(s.localDecl()); return; }
			if (s.globalDecl() != null) { EmitGlobalDecl(s.globalDecl()); return; }
			if (s.functionDecl() != null) { EmitFunction(s.functionDecl()); return; }
			if (s.onHandler() != null) { EmitOnHandler(s.onHandler()); return; }
			if (s.ifStatement() != null) { EmitIf(s.ifStatement()); return; }
			if (s.whileStatement() != null) { EmitWhile(s.whileStatement()); return; }
			if (s.forNumeric() != null) { EmitForNumeric(s.forNumeric()); return; }
			if (s.forEach() != null) { EmitForEach(s.forEach()); return; }
			if (s.repeatStatement() != null) { EmitRepeat(s.repeatStatement()); return; }
			if (s.doBlock() != null) { EmitStatements(s.doBlock().block().statement()); return; }
			if (s.returnStatement() != null) { EmitReturn(s.returnStatement()); return; }
			if (s.breakStatement() != null) { EmitBreak(s.breakStatement()); return; }
			if (s.emitStatement() != null) { EmitEmit(s.emitStatement()); return; }
			if (s.waitStatement() != null) { EmitWait(s.waitStatement()); return; }
			if (s.yieldStatement() != null) { builder.Emit(EDiligentOpcode.YIELD); return; }
			if (s.processStatement() != null) { EmitProcess(s.processStatement()); return; }
			if (s.assignStatement() != null) { EmitAssign(s.assignStatement()); return; }
			if (s.expressionStatement() != null) { EmitExpression(s.expressionStatement().expression(), RESULT); return; }
		}

		private void EmitStatements(DiligentLangParser.StatementContext[] statements)
		{
			foreach (var statement in statements)
				EmitStatement(statement);
		}

		#endregion

		#region Declarations

		private void DeclareEvents(DiligentLangParser.EventDeclContext decl)
		{
			foreach (var qualifiedName in decl.qualifiedName())
			{
				string name = string.Join(".", GetQualifiedParts(qualifiedName));

				if (!localEvents.ContainsKey(name))
					localEvents[name] = builder.DeclareEvent(name);
			}
		}

		private void DeclareShape(DiligentLangParser.ObjectDeclContext decl)
		{
			string shapeName = decl.IDENT().GetText();

			if (shapes.ContainsKey(shapeName))
				throw Error(decl, $"DUPLICATE SHAPE '{shapeName}'");

			var fields = decl.fieldDecl();

			var fieldNames = new string[fields.Length];

			var defaults = new DiligentValue[fields.Length];

			for (int i = 0; i < fields.Length; i++)
			{
				fieldNames[i] = fields[i].IDENT().GetText();

				defaults[i] = fields[i].expression() != null
					? EvaluateConstant(fields[i].expression(), fields[i])
					: DiligentValue.Null;
			}

			shapes[shapeName] = builder.DeclareShape(shapeName, fieldNames, defaults);
		}

		private void DeclareFunction(DiligentLangParser.FunctionDeclContext decl)
		{
			string name = decl.IDENT().GetText();

			if (functions.ContainsKey(name))
				throw Error(decl, $"DUPLICATE FUNCTION '{name}'");

			int arity = decl.parameterList()?.IDENT().Length ?? 0;

			functions[name] = new FunctionEntry
			{
				Label = builder.DefineLabel($"fn_{name}"),
				Arity = arity,
				IsAsync = decl.ASYNC() != null
			};
		}

		private void EmitLocalDecl(DiligentLangParser.LocalDeclContext decl)
		{
			string name = decl.IDENT().GetText();

			int slot = scope.DeclareLocal(name);

			if (decl.expression() != null)
			{
				EmitExpression(decl.expression(), slot);

				TrackShape(name, decl.expression());
			}
			else
			{
				builder.Emit(EDiligentOpcode.LDNULL, DiligentOperand.Slot(slot));
			}
		}

		private void EmitGlobalDecl(DiligentLangParser.GlobalDeclContext decl)
		{
			string name = decl.IDENT().GetText();

			int globalSlot = builder.DeclareGlobal(name);

			if (decl.expression() != null)
			{
				EmitExpression(decl.expression(), TMP0);

				builder.Emit(EDiligentOpcode.STGLOB,
					DiligentOperand.GlobalSlot(globalSlot), DiligentOperand.Slot(TMP0));
			}
		}

		private void TrackShape(string localName, DiligentLangParser.ExpressionContext expression)
		{
			// `local p = Player()` → remember p's shape for member access.
			string ctor = TryGetConstructorShape(expression);

			if (ctor != null)
				scope.SetLocalShape(localName, ctor);
		}

		private void EmitFunction(DiligentLangParser.FunctionDeclContext decl)
		{
			string name = decl.IDENT().GetText();

			var entry = functions[name];

			// Jump over the function body (it's not executed inline).
			var afterFunction = builder.DefineLabel("after_" + name);

			builder.EmitJump(EDiligentOpcode.JMP, afterFunction);

			builder.MarkLabel(entry.Label);

			builder.AddFunctionInfo(builder.InstructionCount, entry.Arity);

			var previousScope = scope;

			bool previousAsync = insideAsync;

			int previousScratchBase = scratchBase;

			// Params occupy slots 0..arity-1 (the ABI copies them there);
			// scratch and locals live above.
			scratchBase = entry.Arity;

			scope = NewFunctionScope();

			insideAsync = entry.IsAsync;

			functionDepth++;

			if (decl.parameterList() != null)
			{
				int paramSlot = 0;

				foreach (var param in decl.parameterList().IDENT())
					scope.DeclareLocalAt(param.GetText(), paramSlot++);
			}

			EmitStatements(decl.block().statement());

			builder.Emit(EDiligentOpcode.RET);

			functionDepth--;

			scope = previousScope;

			insideAsync = previousAsync;

			scratchBase = previousScratchBase;

			builder.MarkLabel(afterFunction);
		}

		#endregion

		#region Control flow

		private void EmitIf(DiligentLangParser.IfStatementContext ifStmt)
		{
			var endLabel = builder.DefineLabel("endif");

			// if-branch: jump to next clause when condition is false
			var nextClause = builder.DefineLabel("if_next0");

			EmitCondition(ifStmt.expression(), TMP0);

			builder.EmitJump(EDiligentOpcode.JMPNIF, nextClause, DiligentOperand.Slot(TMP0));

			EmitStatements(ifStmt.block().statement());

			builder.EmitJump(EDiligentOpcode.JMP, endLabel);

			var elseifClauses = ifStmt.elseifClause();

			builder.MarkLabel(nextClause);

			for (int i = 0; i < elseifClauses.Length; i++)
			{
				var clause = elseifClauses[i];

				var next = builder.DefineLabel($"if_next{i + 1}");

				EmitCondition(clause.expression(), TMP0);

				builder.EmitJump(EDiligentOpcode.JMPNIF, next, DiligentOperand.Slot(TMP0));

				EmitStatements(clause.block().statement());

				builder.EmitJump(EDiligentOpcode.JMP, endLabel);

				builder.MarkLabel(next);
			}

			if (ifStmt.elseClause() != null)
				EmitStatements(ifStmt.elseClause().block().statement());

			builder.MarkLabel(endLabel);
		}

		private void EmitWhile(DiligentLangParser.WhileStatementContext whileStmt)
		{
			var loopStart = builder.DefineLabel("while");
			var loopEnd = builder.DefineLabel("while_end");

			builder.MarkLabel(loopStart);

			EmitCondition(whileStmt.expression(), TMP0);

			builder.EmitJump(EDiligentOpcode.JMPNIF, loopEnd, DiligentOperand.Slot(TMP0));

			var previousBreak = scope.BreakLabel;

			scope.BreakLabel = loopEnd;

			EmitStatements(whileStmt.block().statement());

			builder.EmitJump(EDiligentOpcode.JMP, loopStart);

			builder.MarkLabel(loopEnd);

			scope.BreakLabel = previousBreak;
		}

		private void EmitForNumeric(DiligentLangParser.ForNumericContext forStmt)
		{
			// for i = start, stop[, step] do ... end
			string varName = forStmt.IDENT().GetText();

			var exprs = forStmt.expression();

			int varSlot = scope.DeclareLocal(varName);

			EmitExpression(exprs[0], varSlot); // start

			int stopSlot = scope.DeclareLocal("__stop_" + varName);

			EmitExpression(exprs[1], stopSlot); // stop

			int stepSlot = scope.DeclareLocal("__step_" + varName);

			if (exprs.Length > 2)
			{
				EmitExpression(exprs[2], stepSlot);
			}
			else
			{
				builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(stepSlot), DiligentOperand.Inline(1));
			}

			var loopStart = builder.DefineLabel("for");
			var loopEnd = builder.DefineLabel("for_end");

			builder.MarkLabel(loopStart);

			// condition: i <= stop  (LE)
			builder.Emit(EDiligentOpcode.LEQ,
				DiligentOperand.Slot(TMP0), DiligentOperand.Slot(varSlot), DiligentOperand.Slot(stopSlot));

			builder.EmitJump(EDiligentOpcode.JMPNIF, loopEnd, DiligentOperand.Slot(TMP0));

			var previousBreak = scope.BreakLabel;

			scope.BreakLabel = loopEnd;

			EmitStatements(forStmt.block().statement());

			// i += step
			builder.Emit(EDiligentOpcode.ADD_I,
				DiligentOperand.Slot(varSlot), DiligentOperand.Slot(varSlot), DiligentOperand.Slot(stepSlot));

			builder.EmitJump(EDiligentOpcode.JMP, loopStart);

			builder.MarkLabel(loopEnd);

			scope.BreakLabel = previousBreak;
		}

		private void EmitForEach(DiligentLangParser.ForEachContext forStmt)
		{
			// for x in list do ... end → index loop over LENC/LGET
			string varName = forStmt.IDENT().GetText();

			int listSlot = scope.DeclareLocal("__list_" + varName);

			EmitExpression(forStmt.expression(), listSlot);

			int lenSlot = scope.DeclareLocal("__len_" + varName);

			builder.Emit(EDiligentOpcode.LENC, DiligentOperand.Slot(lenSlot), DiligentOperand.Slot(listSlot));

			int indexSlot = scope.DeclareLocal("__idx_" + varName);

			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(indexSlot), DiligentOperand.Inline(0));

			int varSlot = scope.DeclareLocal(varName);

			var loopStart = builder.DefineLabel("foreach");
			var loopEnd = builder.DefineLabel("foreach_end");

			builder.MarkLabel(loopStart);

			builder.Emit(EDiligentOpcode.LT,
				DiligentOperand.Slot(TMP0), DiligentOperand.Slot(indexSlot), DiligentOperand.Slot(lenSlot));

			builder.EmitJump(EDiligentOpcode.JMPNIF, loopEnd, DiligentOperand.Slot(TMP0));

			// x = list[index]
			builder.Emit(EDiligentOpcode.LGET,
				DiligentOperand.Slot(varSlot), DiligentOperand.Slot(listSlot), DiligentOperand.Slot(indexSlot));

			var previousBreak = scope.BreakLabel;

			scope.BreakLabel = loopEnd;

			EmitStatements(forStmt.block().statement());

			// index++
			builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(TMP1), DiligentOperand.Inline(1));
			builder.Emit(EDiligentOpcode.ADD_I,
				DiligentOperand.Slot(indexSlot), DiligentOperand.Slot(indexSlot), DiligentOperand.Slot(TMP1));

			builder.EmitJump(EDiligentOpcode.JMP, loopStart);

			builder.MarkLabel(loopEnd);

			scope.BreakLabel = previousBreak;
		}

		private void EmitRepeat(DiligentLangParser.RepeatStatementContext repeatStmt)
		{
			var loopStart = builder.DefineLabel("repeat");

			builder.MarkLabel(loopStart);

			var previousBreak = scope.BreakLabel;

			var loopEnd = builder.DefineLabel("repeat_end");

			scope.BreakLabel = loopEnd;

			EmitStatements(repeatStmt.block().statement());

			// until condition: jump back while condition is FALSE
			EmitCondition(repeatStmt.expression(), TMP0);

			builder.EmitJump(EDiligentOpcode.JMPNIF, loopStart, DiligentOperand.Slot(TMP0));

			builder.MarkLabel(loopEnd);

			scope.BreakLabel = previousBreak;
		}

		private void EmitReturn(DiligentLangParser.ReturnStatementContext returnStmt)
		{
			if (returnStmt.expression() != null)
			{
				// Top-level return: the value must land in frame slot 0, which
				// the machine captures as the process exit code.
				if (functionDepth == 0)
				{
					EmitExpression(returnStmt.expression(), RESULT);

					builder.Emit(EDiligentOpcode.RET, DiligentOperand.Slot(RESULT));
				}
				else
				{
					EmitExpression(returnStmt.expression(), TMP0);

					builder.Emit(EDiligentOpcode.RET, DiligentOperand.Slot(TMP0));
				}
			}
			else
			{
				builder.Emit(EDiligentOpcode.RET);
			}
		}

		private void EmitBreak(DiligentLangParser.BreakStatementContext breakStmt)
		{
			if (!scope.BreakLabel.HasValue)
				throw Error(breakStmt, "BREAK OUTSIDE A LOOP");

			builder.EmitJump(EDiligentOpcode.JMP, scope.BreakLabel.Value);
		}

		/// <summary>Emit a condition expression; the result must be Bool.</summary>
		private void EmitCondition(DiligentLangParser.ExpressionContext expression, int dest)
		{
			EmitExpression(expression, dest);
		}

		#endregion

		#region Events & async

		private void EmitOnHandler(DiligentLangParser.OnHandlerContext onStmt)
		{
			int eventId = ResolveEvent(onStmt.qualifiedName(), onStmt);

			var handlerLabel = builder.DefineLabel("on_handler");

			builder.EmitLabelTarget(EDiligentOpcode.ON,
				DiligentOperand.Binding(eventId), handlerLabel, DiligentOperand.Inline(0));

			var afterHandler = builder.DefineLabel("after_handler");

			builder.EmitJump(EDiligentOpcode.JMP, afterHandler);

			builder.MarkLabel(handlerLabel);

			var previousScope = scope;

			scope = NewFunctionScope();

			EmitStatements(onStmt.block().statement());

			builder.Emit(EDiligentOpcode.HALT);

			scope = previousScope;

			builder.MarkLabel(afterHandler);
		}

		private void EmitEmit(DiligentLangParser.EmitStatementContext emitStmt)
		{
			int eventId = ResolveEvent(emitStmt.qualifiedName(), emitStmt);

			int arity = 0;

			if (emitStmt.callArgs()?.expression() != null)
			{
				var args = emitStmt.callArgs().expression();

				arity = args.Length;

				for (int a = 0; a < args.Length; a++)
					EmitExpression(args[a], ARGS_BASE + a);
			}

			builder.Emit(EDiligentOpcode.EMIT,
				DiligentOperand.Binding(eventId),
				DiligentOperand.Slot(ARGS_BASE),
				DiligentOperand.Inline(arity));
		}

		private void EmitWait(DiligentLangParser.WaitStatementContext waitStmt)
		{
			bool millis = waitStmt.WAITMS() != null;

			EmitExpression(waitStmt.expression(), TMP0);

			if (millis)
			{
				builder.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(TMP0));
			}
			else
			{
				// seconds (float) → ms
				builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(TMP1),
					DiligentOperand.Const(builder.AddConstant(DiligentValue.FromFloat(1000.0))));

				builder.Emit(EDiligentOpcode.MUL,
					DiligentOperand.Slot(TMP0), DiligentOperand.Slot(TMP0), DiligentOperand.Slot(TMP1));

				builder.Emit(EDiligentOpcode.CONV, DiligentOperand.Slot(TMP0), DiligentOperand.Slot(TMP0),
					DiligentOperand.Const(builder.AddStringConstant("int")));

				builder.Emit(EDiligentOpcode.WAIT, DiligentOperand.Slot(TMP0));
			}
		}

		#endregion

		#region Processes

		private void EmitProcess(DiligentLangParser.ProcessStatementContext proc)
		{
			if (proc is DiligentLangParser.PstartStmtContext) { EmitProcessControl(EDiligentOpcode.PSTART, ((DiligentLangParser.PstartStmtContext)proc).expression()); return; }
			if (proc is DiligentLangParser.PpauseStmtContext) { EmitProcessControl(EDiligentOpcode.PPAUSE, ((DiligentLangParser.PpauseStmtContext)proc).expression()); return; }
			if (proc is DiligentLangParser.PresumeStmtContext) { EmitProcessControl(EDiligentOpcode.PRESUME, ((DiligentLangParser.PresumeStmtContext)proc).expression()); return; }
			if (proc is DiligentLangParser.PstopStmtContext) { EmitProcessControl(EDiligentOpcode.PSTOP, ((DiligentLangParser.PstopStmtContext)proc).expression()); return; }

			if (proc is DiligentLangParser.PstepStmtContext pstep)
			{
				EmitExpression(pstep.expression(0), TMP0);
				EmitExpression(pstep.expression(1), TMP1);

				builder.Emit(EDiligentOpcode.PSTEP, DiligentOperand.Slot(TMP0), DiligentOperand.Slot(TMP1));

				return;
			}

			if (proc is DiligentLangParser.PsetStmtContext pset)
			{
				EmitExpression(pset.expression(0), TMP0); // handle
				// global name must be a string literal
				string globalName = ExtractStringLiteral(pset.expression(1), pset);
				EmitExpression(pset.expression(2), TMP2); // value

				builder.Emit(EDiligentOpcode.PSET,
					DiligentOperand.Slot(TMP0),
					DiligentOperand.Const(builder.AddStringConstant(globalName)),
					DiligentOperand.Slot(TMP2));

				return;
			}

			throw Error(proc, "UNSUPPORTED PROCESS STATEMENT");
		}

		private void EmitProcessControl(EDiligentOpcode opcode, DiligentLangParser.ExpressionContext handleExpr)
		{
			EmitExpression(handleExpr, TMP0);

			builder.Emit(opcode, DiligentOperand.Slot(TMP0));
		}

		#endregion

		#region Assignment & calls

		private void EmitAssign(DiligentLangParser.AssignStatementContext assign)
		{
			var target = assign.postfixExpression();

			// plain local or global: x = expr
			if (target.primaryExpression()?.IDENT() != null
				&& target.DOT().Length == 0
				&& target.callArgs().Length == 0)
			{
				string name = target.primaryExpression().IDENT().GetText();

				if (scope.TryGetLocal(name, out int slot))
				{
					EmitExpression(assign.expression(), slot);

					return;
				}

				if (TryGetGlobalSlot(name, out int globalSlot))
				{
					EmitExpression(assign.expression(), TMP0);

					builder.Emit(EDiligentOpcode.STGLOB,
						DiligentOperand.GlobalSlot(globalSlot), DiligentOperand.Slot(TMP0));

					return;
				}

				throw Error(assign, UnknownSymbol(name), SuggestVariable(name));
			}

			// member assignment: obj.field = expr
			var memberPath = TryGetMemberPath(target);

			if (memberPath != null && memberPath.IsMemberSet)
			{
				EmitExpression(assign.expression(), TMP2);

				builder.Emit(EDiligentOpcode.SETPROP,
					DiligentOperand.Slot(memberPath.ObjectSlot),
					DiligentOperand.Inline(memberPath.MemberIndex),
					DiligentOperand.Slot(TMP2));

				return;
			}

			throw Error(assign, "UNSUPPORTED ASSIGNMENT TARGET");
		}

		#endregion

		#region Expressions

		/// <summary>Emit an expression; the result lands in <paramref name="dest"/>.</summary>
		private void EmitExpression(DiligentLangParser.ExpressionContext expression, int dest)
		{
			EmitOr(expression.orExpression(), dest, 0);
		}

		// Binary operators evaluate the LHS into `dest` and each subsequent
		// operand into `dest + 1`, so a nested RHS subexpression recursing into
		// the same helper naturally uses `dest + 2`, `dest + 3`, … — operands
		// never clobber each other (scratch region is sized for this).

		private void EmitOr(DiligentLangParser.OrExpressionContext or, int dest, int depth)
		{
			var operands = or.andExpression();

			EmitAnd(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitAnd(operands[i], TempFor(depth + 1), depth + 1);

				builder.Emit(EDiligentOpcode.OR,
					DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitAnd(DiligentLangParser.AndExpressionContext and, int dest, int depth)
		{
			var operands = and.equalityExpression();

			EmitEquality(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitEquality(operands[i], TempFor(depth + 1), depth + 1);

				builder.Emit(EDiligentOpcode.AND,
					DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitEquality(DiligentLangParser.EqualityExpressionContext eq, int dest, int depth)
		{
			var operands = eq.relationalExpression();

			EmitRelational(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitRelational(operands[i], TempFor(depth + 1), depth + 1);

				var op = eq.GetChild(i * 2 - 1).GetText() == "==" ? EDiligentOpcode.EQ : EDiligentOpcode.NEQ;

				builder.Emit(op, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitRelational(DiligentLangParser.RelationalExpressionContext rel, int dest, int depth)
		{
			var operands = rel.concatExpression();

			EmitConcat(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitConcat(operands[i], TempFor(depth + 1), depth + 1);

				string opText = rel.GetChild(i * 2 - 1).GetText();

				var op = opText == "<" ? EDiligentOpcode.LT
					: opText == "<=" ? EDiligentOpcode.LEQ
					: opText == ">" ? EDiligentOpcode.GT
					: EDiligentOpcode.GEQ;

				builder.Emit(op, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitConcat(DiligentLangParser.ConcatExpressionContext concat, int dest, int depth)
		{
			var operands = concat.additiveExpression();

			EmitAdditive(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitAdditive(operands[i], TempFor(depth + 1), depth + 1);

				builder.Emit(EDiligentOpcode.ADD,
					DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitAdditive(DiligentLangParser.AdditiveExpressionContext add, int dest, int depth)
		{
			var operands = add.multiplicativeExpression();

			EmitMultiplicative(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitMultiplicative(operands[i], TempFor(depth + 1), depth + 1);

				string opText = add.GetChild(i * 2 - 1).GetText();

				var op = opText == "+" ? EDiligentOpcode.ADD : EDiligentOpcode.SUB;

				builder.Emit(op, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitMultiplicative(DiligentLangParser.MultiplicativeExpressionContext mul, int dest, int depth)
		{
			var operands = mul.unaryExpression();

			EmitUnary(operands[0], dest, depth);

			for (int i = 1; i < operands.Length; i++)
			{
				EmitUnary(operands[i], TempFor(depth + 1), depth + 1);

				string opText = mul.GetChild(i * 2 - 1).GetText();

				var op = opText == "*" ? EDiligentOpcode.MUL
					: opText == "/" ? EDiligentOpcode.DIV
					: opText == "//" ? EDiligentOpcode.IDIV
					: EDiligentOpcode.MOD;

				builder.Emit(op, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitUnary(DiligentLangParser.UnaryExpressionContext unary, int dest, int depth)
		{
			if (unary.unaryExpression() != null)
			{
				bool isMinus = unary.MINUS() != null;

				EmitUnary(unary.unaryExpression(), dest, depth);

				if (isMinus)
				{
					builder.Emit(EDiligentOpcode.NEG, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest));
				}
				else
				{
					builder.Emit(EDiligentOpcode.NOT, DiligentOperand.Slot(dest), DiligentOperand.Slot(dest));
				}

				return;
			}

			EmitPower(unary.powerExpression(), dest, depth);
		}

		private void EmitPower(DiligentLangParser.PowerExpressionContext power, int dest, int depth)
		{
			EmitPostfix(power.postfixExpression(), dest, depth);

			if (power.unaryExpression() != null)
			{
				EmitUnary(power.unaryExpression(), TempFor(depth + 1), depth + 1);

				builder.Emit(EDiligentOpcode.POW,
					DiligentOperand.Slot(dest), DiligentOperand.Slot(dest), DiligentOperand.Slot(TempFor(depth + 1)));
			}
		}

		private void EmitPostfix(DiligentLangParser.PostfixExpressionContext postfix, int dest, int depth)
		{
			var primary = postfix.primaryExpression();

			// Host function call: Name(args) or a.b.Name(args)
			if (postfix.callArgs().Length > 0)
			{
				EmitCall(postfix, dest);

				return;
			}

			// Member access: obj.field
			var memberPath = TryGetMemberPath(postfix);

			if (memberPath != null)
			{
				builder.Emit(EDiligentOpcode.GETPROP,
					DiligentOperand.Slot(dest),
					DiligentOperand.Slot(memberPath.ObjectSlot),
					DiligentOperand.Inline(memberPath.MemberIndex));

				return;
			}

			EmitPrimary(primary, dest);
		}

		private void EmitCall(DiligentLangParser.PostfixExpressionContext postfix, int dest)
			=> EmitCallInternal(postfix, dest, requireAsync: false);

		/// <summary>Emit a call. When <paramref name="requireAsync"/> is set
		/// (i.e. the call is the direct target of `await`), the callee must be
		/// asynchronous — otherwise awaiting it would never suspend.</summary>
		private void EmitCallInternal(
			DiligentLangParser.PostfixExpressionContext postfix,
			int dest,
			bool requireAsync)
		{
			string functionName = ResolveCallName(postfix);

			var args = postfix.callArgs()[0].expression();

			// Built-in conversions: int(x) / long(x) / float(x) / string(x) / bool(x)
			if (args.Length == 1 && IsConversionName(functionName))
			{
				EmitExpression(args[0], TMP0);

				builder.Emit(EDiligentOpcode.CONV,
					DiligentOperand.Slot(dest), DiligentOperand.Slot(TMP0),
					DiligentOperand.Const(builder.AddStringConstant(functionName)));

				return;
			}

			for (int a = 0; a < args.Length; a++)
				EmitExpression(args[a], ARGS_BASE + a);

			// Shape constructor? Player()
			if (shapes.TryGetValue(functionName, out int shapeId))
			{
				if (requireAsync)
					throw Error(postfix, $"CANNOT AWAIT CONSTRUCTOR '{functionName}'");

				builder.Emit(EDiligentOpcode.NEWOBJ,
					DiligentOperand.Slot(dest), DiligentOperand.Inline(shapeId));

				return;
			}

			// Script function?
			if (functions.TryGetValue(functionName, out var entry))
			{
				if (requireAsync && !entry.IsAsync)
					throw Error(postfix, $"CANNOT AWAIT NON-ASYNC FUNCTION '{functionName}'");

				if (entry.IsAsync)
				{
					builder.EmitLabelTarget(EDiligentOpcode.FSPAWN,
						DiligentOperand.Slot(dest), entry.Label, DiligentOperand.Slot(ARGS_BASE));
				}
				else
				{
					builder.EmitLabelTarget(EDiligentOpcode.SCALL,
						DiligentOperand.Slot(dest), entry.Label, DiligentOperand.Slot(ARGS_BASE));
				}

				return;
			}

			// Host function?
			if (manifest.TryGetFunction(functionName, out var hostFunction))
			{
				if (hostFunction.Arity != args.Length)
					throw Error(postfix,
						$"FUNCTION '{functionName}' EXPECTS {hostFunction.Arity} ARGS, GOT {args.Length}");

				if (requireAsync && !hostFunction.IsAsync)
					throw Error(postfix, $"CANNOT AWAIT NON-ASYNC FUNCTION '{functionName}'");

				var opcode = hostFunction.IsAsync ? EDiligentOpcode.CALLA : EDiligentOpcode.CALL;

				builder.Emit(opcode,
					DiligentOperand.Slot(dest),
					DiligentOperand.Binding(hostFunction.Id),
					DiligentOperand.Slot(ARGS_BASE));

				return;
			}

			throw Error(postfix, UnknownSymbol(functionName), SuggestFunction(functionName));
		}

		private void EmitPrimary(DiligentLangParser.PrimaryExpressionContext primary, int dest)
		{
			if (primary.literal() != null) { EmitLiteral(primary.literal(), dest); return; }

			if (primary.AWAIT() != null)
			{
				// await is legal in async functions and in the top-level
				// program body (the main fiber). Inside a plain function it
				// would block without a resumption model.
				if (!insideAsync && functionDepth > 0)
					throw Error(primary, "AWAIT OUTSIDE AN async FUNCTION OR THE PROGRAM BODY");

				var target = primary.postfixExpression();

				// await AsyncFn() → a single CALLA (the async call itself
				// suspends and yields the result; no extra AWAIT). The callee
				// must be async.
				if (target.callArgs().Length > 0)
				{
					EmitCallInternal(target, dest, requireAsync: true);

					return;
				}

				// await Event.Name → AWAITEVT (event reference, not a value).
				if (TryResolveEventFromPostfix(target, out int eventId, out _))
				{
					builder.Emit(EDiligentOpcode.AWAITEVT, DiligentOperand.Slot(dest), DiligentOperand.Binding(eventId));

					return;
				}

				// await <task | process handle | fiber variable> → generic AWAIT.
				EmitPostfix(target, TMP1, 0);

				builder.Emit(EDiligentOpcode.AWAIT, DiligentOperand.Slot(dest), DiligentOperand.Slot(TMP1));

				return;
			}

			if (primary.SPAWN() != null)
			{
				// spawn "programName" — the program name is a compile-time
				// constant (SPAWN resolves it from the host's program library).
				string programName = ExtractStringLiteral(primary.expression(), primary);

				builder.Emit(EDiligentOpcode.SPAWN,
					DiligentOperand.Slot(dest),
					DiligentOperand.Const(builder.AddStringConstant(programName)));

				return;
			}

			if (primary.IDENT() != null)
			{
				string name = primary.IDENT().GetText();

				if (scope.TryGetLocal(name, out int slot))
				{
					if (slot != dest)
						builder.Emit(EDiligentOpcode.MOV, DiligentOperand.Slot(dest), DiligentOperand.Slot(slot));

					return;
				}

				if (TryGetGlobalSlot(name, out int globalSlot))
				{
					builder.Emit(EDiligentOpcode.LDGLOB, DiligentOperand.Slot(dest), DiligentOperand.GlobalSlot(globalSlot));

					return;
				}

				throw Error(primary, UnknownSymbol(name), SuggestVariable(name));
			}

			if (primary.expression() != null)
			{
				EmitExpression(primary.expression(), dest);

				return;
			}

			throw Error(primary, "UNSUPPORTED EXPRESSION");
		}

		private void EmitLiteral(DiligentLangParser.LiteralContext literal, int dest)
		{
			var node = literal.GetChild(0);

			string text = node.GetText();

			switch (((ITerminalNode)node).Symbol.Type)
			{
				case DiligentLangParser.INT:
					builder.Emit(EDiligentOpcode.LDI, DiligentOperand.Slot(dest),
						DiligentOperand.Inline(int.Parse(text, CultureInfo.InvariantCulture)));
					break;

				case DiligentLangParser.LONG:
					builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(builder.AddConstant(
							DiligentValue.FromLong(long.Parse(text.TrimEnd('l', 'L'), CultureInfo.InvariantCulture)))));
					break;

				case DiligentLangParser.FLOAT:
					builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(builder.AddConstant(
							DiligentValue.FromFloat(ParseFloat(text)))));
					break;

				case DiligentLangParser.STRING:
					builder.Emit(EDiligentOpcode.LDSTR, DiligentOperand.Slot(dest),
						DiligentOperand.Const(builder.AddStringConstant(Unescape(text.Substring(1, text.Length - 2)))));
					break;

				case DiligentLangParser.TRUE:
					builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(builder.AddConstant(DiligentValue.FromBool(true))));
					break;

				case DiligentLangParser.FALSE:
					builder.Emit(EDiligentOpcode.LDCONST, DiligentOperand.Slot(dest),
						DiligentOperand.Const(builder.AddConstant(DiligentValue.FromBool(false))));
					break;

				case DiligentLangParser.NULL:
					builder.Emit(EDiligentOpcode.LDNULL, DiligentOperand.Slot(dest));
					break;
			}
		}

		#endregion

		#region Resolution helpers

		private sealed class MemberPath
		{
			public int ObjectSlot;
			public int MemberIndex;
			public bool IsMemberSet;
		}

		private MemberPath TryGetMemberPath(DiligentLangParser.PostfixExpressionContext postfix)
		{
			var primary = postfix.primaryExpression();

			if (primary?.IDENT() == null || postfix.DOT().Length != 1 || postfix.callArgs().Length > 0)
				return null;

			string objectName = primary.IDENT().GetText();

			if (!scope.TryGetLocal(objectName, out int objectSlot))
				return null;

			if (!scope.TryGetLocalShape(objectName, out string shapeName))
				return null;

			if (!shapes.TryGetValue(shapeName, out int shapeId))
				return null;

			string fieldName = postfix.IDENT()[0].GetText();

			var shape = builder.GetShape(shapeId);

			int memberIndex = shape.IndexOfField(fieldName);

			if (memberIndex < 0)
				throw Error(postfix, $"SHAPE '{shapeName}' HAS NO FIELD '{fieldName}'");

			return new MemberPath
			{
				ObjectSlot = objectSlot,
				MemberIndex = memberIndex,
				IsMemberSet = true
			};
		}

		private string ResolveCallName(DiligentLangParser.PostfixExpressionContext postfix)
		{
			var primary = postfix.primaryExpression();

			var sb = new System.Text.StringBuilder();

			sb.Append(primary.IDENT()?.GetText() ?? string.Empty);

			foreach (var ident in postfix.IDENT())
			{
				sb.Append('.').Append(ident.GetText());
			}

			return sb.ToString();
		}

		private string TryGetConstructorShape(DiligentLangParser.ExpressionContext expression)
		{
			// Detect `Name()` where Name is a declared shape.
			var postfix = expression?.orExpression()?.andExpression()?[0]
				?.equalityExpression()?[0]?.relationalExpression()?[0]
				?.concatExpression()?[0]?.additiveExpression()?[0]
				?.multiplicativeExpression()?[0]?.unaryExpression()?[0]
				?.powerExpression()?.postfixExpression();

			if (postfix == null || postfix.callArgs().Length == 0 || postfix.DOT().Length > 0)
				return null;

			string name = postfix.primaryExpression()?.IDENT()?.GetText();

			return name != null && shapes.ContainsKey(name) ? name : null;
		}

		private static bool IsConversionName(string name)
		{
			return name == "int" || name == "long" || name == "float"
				|| name == "string" || name == "bool";
		}

		/// <summary>Try to interpret a postfix (a.b.c with no call) as an event
		/// reference (local or host). Used by `await Event.Name`.</summary>
		private bool TryResolveEventFromPostfix(
			DiligentLangParser.PostfixExpressionContext postfix,
			out int eventId,
			out string eventName)
		{
			eventId = -1;

			eventName = null;

			var primary = postfix.primaryExpression();

			if (primary?.IDENT() == null)
				return false;

			var sb = new System.Text.StringBuilder(primary.IDENT().GetText());

			foreach (var ident in postfix.IDENT())
				sb.Append('.').Append(ident.GetText());

			eventName = sb.ToString();

			if (localEvents.TryGetValue(eventName, out int localIndex))
			{
				eventId = hostEventCount + localIndex;

				return true;
			}

			if (manifest.TryGetEvent(eventName, out var hostEvent))
			{
				eventId = hostEvent.Id;

				return true;
			}

			return false;
		}

		private int ResolveEvent(DiligentLangParser.QualifiedNameContext name, ParserRuleContext context)
		{
			string eventName = string.Join(".", GetQualifiedParts(name));

			if (localEvents.TryGetValue(eventName, out int localIndex))
				return hostEventCount + localIndex;

			if (manifest.TryGetEvent(eventName, out var hostEvent))
				return hostEvent.Id;

			throw Error(context, UnknownSymbol(eventName), SuggestEvent(eventName));
		}

		private IEnumerable<string> GetQualifiedParts(DiligentLangParser.QualifiedNameContext name)
		{
			foreach (var ident in name.IDENT())
				yield return ident.GetText();
		}

		private bool TryGetGlobalSlot(string name, out int slot)
		{
			// Globals are declared via `global x`; the builder tracks them.
			return builder.TryGetGlobalSlot(name, out slot);
		}

		private string ExtractStringLiteral(DiligentLangParser.ExpressionContext expression, ParserRuleContext context)
		{
			var literal = expression?.orExpression()?.andExpression()?[0]
				?.equalityExpression()?[0]?.relationalExpression()?[0]
				?.concatExpression()?[0]?.additiveExpression()?[0]
				?.multiplicativeExpression()?[0]?.unaryExpression()?[0]
				?.powerExpression()?.postfixExpression()?.primaryExpression()?.literal();

			if (literal?.STRING() == null)
				throw Error(context, "EXPECTED A STRING LITERAL");

			string text = literal.STRING().GetText();

			return Unescape(text.Substring(1, text.Length - 2));
		}

		private DiligentValue EvaluateConstant(
			DiligentLangParser.ExpressionContext expression,
			ParserRuleContext context)
		{
			var literal = expression?.orExpression()?.andExpression()?[0]
				?.equalityExpression()?[0]?.relationalExpression()?[0]
				?.concatExpression()?[0]?.additiveExpression()?[0]
				?.multiplicativeExpression()?[0]?.unaryExpression()?[0]
				?.powerExpression()?.postfixExpression()?.primaryExpression()?.literal();

			if (literal == null)
				throw Error(context, "SHAPE DEFAULTS MUST BE CONSTANT LITERALS");

			if (literal.INT() != null)
				return DiligentValue.FromInt(int.Parse(literal.INT().GetText(), CultureInfo.InvariantCulture));

			if (literal.LONG() != null)
				return DiligentValue.FromLong(long.Parse(literal.LONG().GetText().TrimEnd('l', 'L'), CultureInfo.InvariantCulture));

			if (literal.FLOAT() != null)
				return DiligentValue.FromFloat(ParseFloat(literal.FLOAT().GetText()));

			if (literal.STRING() != null)
			{
				string t = literal.STRING().GetText();

				return DiligentValue.FromString(Unescape(t.Substring(1, t.Length - 2)));
			}

			if (literal.TRUE() != null) return DiligentValue.FromBool(true);
			if (literal.FALSE() != null) return DiligentValue.FromBool(false);

			return DiligentValue.Null;
		}

		private static double ParseFloat(string text)
		{
			text = text.TrimEnd('f', 'F');

			return double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
		}

		private static string Unescape(string text)
		{
			return text
				.Replace("\\n", "\n")
				.Replace("\\t", "\t")
				.Replace("\\r", "\r")
				.Replace("\\\"", "\"")
				.Replace("\\\\", "\\");
		}

		#endregion

		#region Errors

		private static string UnknownSymbol(string name) => $"UNKNOWN SYMBOL '{name}'";

		private string SuggestFunction(string name) => Suggest(name, Functions());

		private string SuggestVariable(string name) => Suggest(name, Variables());

		private string SuggestEvent(string name) => Suggest(name, Events());

		private IEnumerable<string> Functions()
		{
			foreach (var f in functions.Keys) yield return f;
			foreach (var f in manifest.Functions) yield return f.Name;
		}

		private IEnumerable<string> Variables()
		{
			foreach (var v in manifest.Variables) yield return v.Name;
			foreach (var s in shapes.Keys) yield return s;
		}

		private IEnumerable<string> Events()
		{
			foreach (var e in localEvents.Keys) yield return e;
			foreach (var e in manifest.Events) yield return e.Name;
		}

		private static string Suggest(string name, IEnumerable<string> candidates)
		{
			string best = null;

			int bestDistance = int.MaxValue;

			foreach (var candidate in candidates)
			{
				int distance = Levenshtein(name, candidate);

				if (distance < bestDistance)
				{
					bestDistance = distance;

					best = candidate;
				}
			}

			return bestDistance <= 2 ? best : null;
		}

		private static int Levenshtein(string a, string b)
		{
			if (a == b) return 0;

			var d = new int[a.Length + 1, b.Length + 1];

			for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
			for (int j = 0; j <= b.Length; j++) d[0, j] = j;

			for (int i = 1; i <= a.Length; i++)
			{
				for (int j = 1; j <= b.Length; j++)
				{
					int cost = a[i - 1] == b[j - 1] ? 0 : 1;

					d[i, j] = Math.Min(
						Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
						d[i - 1, j - 1] + cost);
				}
			}

			return d[a.Length, b.Length];
		}

		private DiligentCompileException Error(ParserRuleContext context, string message, string suggestion = null)
		{
			int line = context?.Start?.Line ?? 0;
			int column = context?.Start?.Column ?? 0;

			return new DiligentCompileException(
				new DiligentCompileError(message, line, column, suggestion));
		}

		#endregion
	}
}
