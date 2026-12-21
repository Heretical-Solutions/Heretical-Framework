using System;
using System.Collections.Generic;
using System.Linq;

using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// Rewrites a single method body so it opens a profiling range on entry and
	/// disposes it on every exit path.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The transformation applied to a body is:
	/// </para>
	/// <code>
	/// Scope __dp = DeepProfileWeaverRuntime.Begin("Ns.Type.Method");   // try start
	/// try
	/// {
	///     ... original body; every 'ret' becomes 'stloc ret; leave EXIT' ...
	///     leave EXIT
	/// }
	/// finally
	/// {
	///     DeepProfileWeaverRuntime.DisposeScope(ref __dp);             // handler
	///     endfinally
	/// }
	/// EXIT:
	///   (ldloc ret)?; ret
	/// </code>
	/// <para>
	/// Two details are load-bearing and were established by testing against
	/// Unity's Cecil:
	/// </para>
	/// <list type="bullet">
	/// <item>
	/// The scope is disposed <b>by reference</b>. Passing the struct by value
	/// across the protected region makes its stack footprint part of the
	/// method's <c>MaxStack</c>, which Cecil recomputes incorrectly for inserted
	/// code; the JIT then faults while compiling instead of reporting an invalid
	/// program.
	/// </item>
	/// <item>
	/// <c>TryEnd</c> and <c>HandlerStart</c> are the same instruction, which is
	/// the canonical shape for a finally clause whose protected region exits only
	/// through <c>leave</c>.
	/// </item>
	/// </list>
	/// </remarks>
	internal static class MethodWeaver
	{
		public static bool TryWeave(
			ModuleDefinition module,
			MethodDefinition method,
			TypeReference scopeType,
			MethodReference beginMethod,
			MethodReference disposeMethod,
			bool disposeByReference,
			WeaverConfig config,
			ICollection<WeaverDiagnostic> diagnostics)
		{
			var body = method.Body;

			try
			{
				// Rewriting a body requires Cecil to recompute branch offsets.
				// Without this pair of calls the writer can emit stale offsets,
				// producing an assembly whose leave targets point into the middle
				// of instructions.
				body.SimplifyMacros();

				var processor = body.GetILProcessor();

				var firstInstruction = body.Instructions[0];

				// --- locals -------------------------------------------------
				// The scope handle, and, for non-void methods, a slot for the
				// return value so the finally block runs before returning.
				var scopeVariable = new VariableDefinition(scopeType);
				body.Variables.Add(scopeVariable);

				VariableDefinition returnVariable = null;

				if (method.ReturnType.FullName != "System.Void")
				{
					returnVariable = new VariableDefinition(
						module.ImportReference(method.ReturnType));
					body.Variables.Add(returnVariable);
				}

				// --- prologue -----------------------------------------------
				string markerName = BuildMarkerName(method);

				var loadName = processor.Create(OpCodes.Ldstr, markerName);
				var callBegin = processor.Create(OpCodes.Call, beginMethod);
				var storeScope = processor.Create(OpCodes.Stloc, scopeVariable);

				processor.InsertBefore(firstInstruction, loadName);
				processor.InsertAfter(loadName, callBegin);
				processor.InsertAfter(callBegin, storeScope);

				// --- exit label ---------------------------------------------
				var exitTarget = processor.Create(OpCodes.Nop);

				// --- rewrite returns ----------------------------------------
				// Every 'ret' must stash its value and leave the protected region
				// so the finally block runs exactly once.
				foreach (var instruction in body.Instructions.ToArray())
				{
					if (instruction.OpCode != OpCodes.Ret)
						continue;

					if (returnVariable != null)
					{
						var storeReturn = processor.Create(OpCodes.Stloc, returnVariable);

						processor.InsertBefore(instruction, storeReturn);
					}

					instruction.OpCode = OpCodes.Leave;
					instruction.Operand = exitTarget;
				}

				// A body that does not end in a branch still needs its protected
				// region to exit explicitly, so the try has exactly one exit.
				var trailingLeave = processor.Create(OpCodes.Leave, exitTarget);

				processor.Append(trailingLeave);

				// --- finally handler ----------------------------------------
				var finallyStart = processor.Create(
					disposeByReference ? OpCodes.Ldloca : OpCodes.Ldloc,
					scopeVariable);

				var callDispose = processor.Create(OpCodes.Call, disposeMethod);
				var endFinally = processor.Create(OpCodes.Endfinally);

				// --- exit sequence ------------------------------------------
				var returnValueInstruction = returnVariable != null
					? processor.Create(OpCodes.Ldloc, returnVariable)
					: null;

				var retInstruction = processor.Create(OpCodes.Ret);

				// The handler is emitted before the exit sequence so it cannot be
				// reached by falling out of the protected region.
				processor.Append(finallyStart);
				processor.Append(callDispose);
				processor.Append(endFinally);

				processor.Append(exitTarget);

				if (returnValueInstruction != null)
					processor.Append(returnValueInstruction);

				processor.Append(retInstruction);

				// --- wire the exception handler ------------------------------
				var handler = new ExceptionHandler(ExceptionHandlerType.Finally)
				{
					TryStart = loadName,
					TryEnd = finallyStart,
					HandlerStart = finallyStart,
					HandlerEnd = exitTarget,
				};

				body.ExceptionHandlers.Add(handler);

				body.InitLocals = true;

				body.OptimizeMacros();

				InjectDebugInformation(method, loadName);

				return true;
			}
			catch (Exception ex)
			{
				if (config.VerboseDiagnostics)
				{
					diagnostics.Add(new WeaverDiagnostic(
						WeaverDiagnosticSeverity.Warning,
						$"[DeepProfileWeaver] Skipped {method.FullName}: {ex.Message}"));
				}

				return false;
			}
		}

		private static string BuildMarkerName(
			MethodDefinition method)
		{
			string typeName = method.DeclaringType.FullName.Replace('/', '.');

			return $"{typeName}.{method.Name}";
		}

		/// <summary>
		/// Points the synthetic prologue at the source sequence point of the
		/// original first instruction so stack traces and the debugger still
		/// make sense.
		/// </summary>
		private static void InjectDebugInformation(
			MethodDefinition method,
			Instruction anchor)
		{
			if (!method.DebugInformation.HasSequencePoints)
				return;

			var firstSequencePoint = method.DebugInformation.SequencePoints.FirstOrDefault();

			if (firstSequencePoint == null)
				return;

			var newPoint = new SequencePoint(anchor, firstSequencePoint.Document)
			{
				StartLine = firstSequencePoint.StartLine,
				EndLine = firstSequencePoint.EndLine,
				StartColumn = firstSequencePoint.StartColumn,
				EndColumn = firstSequencePoint.EndColumn,
			};

			// The point belongs at the FRONT of the list, not the back. Cecil's
			// portable-PDB writer encodes sequence-point offsets as deltas in
			// list order — the first point absolute, every later point as a
			// compressed-uint delta from the previous one — and never sorts, so
			// the list has to be ascending by offset. The woven prologue
			// occupies offset 0, so the synthetic point is always the smallest
			// offset; appending it encoded a negative delta that the 30-bit
			// compressed format truncated into a corrupt positive offset on
			// re-read.
			method.DebugInformation.SequencePoints.Insert(0, newPoint);
		}
	}
}
