using System;
using System.Text;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// Default core opcode handlers (families: flow, moves, arithmetic,
	/// comparison, conversion, lists, diagnostics, script-function calls).
	/// Registered into a <see cref="DiligentOpcodeTable"/> at host build time.
	/// </summary>
	public static class DiligentDefaultOpcodes
	{
		public static void Register(DiligentOpcodeTable table)
		{
			// Core flow
			table.Register(EDiligentOpcode.NOP, Nop);
			table.Register(EDiligentOpcode.HALT, Halt);
			table.Register(EDiligentOpcode.FAULT, FaultOp);
			table.Register(EDiligentOpcode.JMP, Jmp);
			table.Register(EDiligentOpcode.JMPIF, JmpIf);
			table.Register(EDiligentOpcode.JMPNIF, JmpNif);
			table.Register(EDiligentOpcode.RET, Ret);
			table.Register(EDiligentOpcode.YIELD, Yield);

			// Constants & moves
			table.Register(EDiligentOpcode.LDNULL, LdNull);
			table.Register(EDiligentOpcode.LDCONST, LdConst);
			table.Register(EDiligentOpcode.LDI, LdInt);
			table.Register(EDiligentOpcode.LDSTR, LdStr);
			table.Register(EDiligentOpcode.MOV, Mov);
			table.Register(EDiligentOpcode.LDGLOB, LdGlob);
			table.Register(EDiligentOpcode.STGLOB, StGlob);
			table.Register(EDiligentOpcode.LDTYPE, LdType);
			table.Register(EDiligentOpcode.LDLIST, LdList);
			table.Register(EDiligentOpcode.LDFUNC, LdFunc);
			table.Register(EDiligentOpcode.LDBIND, LdBind);

			// Arithmetic
			table.Register(EDiligentOpcode.ADD, AddGen);
			table.Register(EDiligentOpcode.ADD_I, AddInt);
			table.Register(EDiligentOpcode.ADD_L, AddLong);
			table.Register(EDiligentOpcode.ADD_F, AddFloat);
			table.Register(EDiligentOpcode.SUB, SubGen);
			table.Register(EDiligentOpcode.SUB_I, SubInt);
			table.Register(EDiligentOpcode.SUB_L, SubLong);
			table.Register(EDiligentOpcode.SUB_F, SubFloat);
			table.Register(EDiligentOpcode.MUL, MulGen);
			table.Register(EDiligentOpcode.MUL_I, MulInt);
			table.Register(EDiligentOpcode.MUL_L, MulLong);
			table.Register(EDiligentOpcode.MUL_F, MulFloat);
			table.Register(EDiligentOpcode.DIV, DivGen);
			table.Register(EDiligentOpcode.DIV_F, DivFloat);
			table.Register(EDiligentOpcode.IDIV, IDivGen);
			table.Register(EDiligentOpcode.IDIV_I, IDivInt);
			table.Register(EDiligentOpcode.MOD, ModGen);
			table.Register(EDiligentOpcode.MOD_I, ModInt);
			table.Register(EDiligentOpcode.MOD_F, ModFloat);
			table.Register(EDiligentOpcode.POW, PowGen);
			table.Register(EDiligentOpcode.NEG, NegGen);
			table.Register(EDiligentOpcode.NEG_I, NegInt);
			table.Register(EDiligentOpcode.NEG_F, NegFloat);
			table.Register(EDiligentOpcode.ABS, AbsGen);
			table.Register(EDiligentOpcode.CEIL, CeilOp);
			table.Register(EDiligentOpcode.FLOOR, FloorOp);
			table.Register(EDiligentOpcode.ROUND, RoundOp);
			table.Register(EDiligentOpcode.MIN, MinGen);
			table.Register(EDiligentOpcode.MAX, MaxGen);
			table.Register(EDiligentOpcode.CLAMP, ClampGen);

			// Comparison & boolean
			table.Register(EDiligentOpcode.EQ, EqGen);
			table.Register(EDiligentOpcode.NEQ, NeqGen);
			table.Register(EDiligentOpcode.LT, LtGen);
			table.Register(EDiligentOpcode.LEQ, LeqGen);
			table.Register(EDiligentOpcode.GT, GtGen);
			table.Register(EDiligentOpcode.GEQ, GeqGen);
			table.Register(EDiligentOpcode.NOT, NotOp);
			table.Register(EDiligentOpcode.AND, AndOp);
			table.Register(EDiligentOpcode.OR, OrOp);
			table.Register(EDiligentOpcode.XOR, XorOp);

			// Conversion
			table.Register(EDiligentOpcode.CONV, ConvOp);
			table.Register(EDiligentOpcode.TRYCONV, TryConvOp);
			table.Register(EDiligentOpcode.TYPEOF, TypeOfOp);
			table.Register(EDiligentOpcode.IS, IsOp);

			// Calls & functions
			table.Register(EDiligentOpcode.CALL, Call);
			table.Register(EDiligentOpcode.CALLA, CallAsync);
			table.Register(EDiligentOpcode.SCALL, SCall);
			table.Register(EDiligentOpcode.INVOKE, Invoke);

			// Async
			table.Register(EDiligentOpcode.WAIT, Wait);
			table.Register(EDiligentOpcode.FSPAWN, FSpawn);

			// Objects
			table.Register(EDiligentOpcode.NEWOBJ, NewObj);
			table.Register(EDiligentOpcode.GETPROP, GetProp);
			table.Register(EDiligentOpcode.SETPROP, SetProp);
			table.Register(EDiligentOpcode.HASPROP, HasProp);

			// Events
			table.Register(EDiligentOpcode.ON, On);
			table.Register(EDiligentOpcode.OFF, Off);
			table.Register(EDiligentOpcode.AWAITEVT, AwaitEvent);
			table.Register(EDiligentOpcode.AWAIT, Await);
			table.Register(EDiligentOpcode.EMIT, Emit);

			// Processes
			table.Register(EDiligentOpcode.SPAWN, Spawn);
			table.Register(EDiligentOpcode.PSTART, PStart);
			table.Register(EDiligentOpcode.PPAUSE, PPause);
			table.Register(EDiligentOpcode.PRESUME, PResume);
			table.Register(EDiligentOpcode.PSTOP, PStop);
			table.Register(EDiligentOpcode.PSTEP, PStep);
			table.Register(EDiligentOpcode.PJOIN, PJoin);
			table.Register(EDiligentOpcode.PSTATUS, PStatus);
			table.Register(EDiligentOpcode.PSET, PSet);
			table.Register(EDiligentOpcode.PGET, PGet);

			// Lists
			table.Register(EDiligentOpcode.LENC, LEnc);
			table.Register(EDiligentOpcode.LGET, LGet);
			table.Register(EDiligentOpcode.LSET, LSet);
			table.Register(EDiligentOpcode.LPUSH, LPush);
			table.Register(EDiligentOpcode.LPOP, LPop);
			table.Register(EDiligentOpcode.LINS, LIns);
			table.Register(EDiligentOpcode.LREM, LRem);
			table.Register(EDiligentOpcode.LCLR, LClr);
			table.Register(EDiligentOpcode.LCAT, LCat);

			// Diagnostics
			table.Register(EDiligentOpcode.PRINT, Print);
			table.Register(EDiligentOpcode.PRINTF, PrintF);
			table.Register(EDiligentOpcode.ASSERT, AssertOp);
			table.Register(EDiligentOpcode.TRACE, TraceOp);
		}

		#region Slot helpers

		private static ref DiligentValue Slot(DiligentExecutionContext ctx, int index)
			=> ref ctx.Fiber.CurrentSlots[index];

		private static DiligentValue ReadSlot(DiligentExecutionContext ctx, int index)
			=> ctx.Fiber.CurrentSlots[index];

		private static void WriteSlot(DiligentExecutionContext ctx, int index, in DiligentValue value)
			=> ctx.Fiber.CurrentSlots[index] = value;

		private static DiligentRuntimeFaultException ExpectKind(
			DiligentExecutionContext ctx,
			in DiligentValue value,
			EDiligentValueKind expected)
		{
			return ctx.Fault($"INVALID VALUE KIND. EXPECTED {expected}, GOT {value.Kind} ({value})");
		}

		private static long ReadInteger(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.Int && value.Kind != EDiligentValueKind.Long)
				throw ExpectKind(ctx, value, EDiligentValueKind.Int);

			return value.Numeric;
		}

		private static double ReadFloat(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.Float)
				throw ExpectKind(ctx, value, EDiligentValueKind.Float);

			return value.Real;
		}

		private static bool ReadBool(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.Bool)
				throw ExpectKind(ctx, value, EDiligentValueKind.Bool);

			return value.Numeric != 0;
		}

		private static DiligentList ReadList(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.List || !(value.Ref is DiligentList list))
				throw ExpectKind(ctx, value, EDiligentValueKind.List);

			return list;
		}

		private static string ReadPoolString(DiligentExecutionContext ctx, int index)
		{
			var value = ctx.ConstantPool[index];

			if (value.Kind != EDiligentValueKind.String)
				throw ctx.Fault($"CONST #{index} IS NOT A STRING (kind: {value.Kind})");

			return value.Ref as string;
		}

		#endregion

		#region Core flow

		private static EDiligentHandlerResult Nop(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult Halt(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ctx.Fiber.State = EDiligentFiberState.Dead;

			return EDiligentHandlerResult.Halt;
		}

		private static EDiligentHandlerResult FaultOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			throw ctx.Fault(ReadPoolString(ctx, i.A.Value) ?? "SCRIPT FAULT");
		}

		private static EDiligentHandlerResult Jmp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ctx.Fiber.PC = i.A.Value;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult JmpIf(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var fiber = ctx.Fiber;

			if (ReadBool(ctx, fiber.CurrentSlots[i.B.Value]))
				fiber.PC = i.A.Value;
			else
				fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult JmpNif(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var fiber = ctx.Fiber;

			if (!ReadBool(ctx, fiber.CurrentSlots[i.B.Value]))
				fiber.PC = i.A.Value;
			else
				fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult Ret(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var fiber = ctx.Fiber;

			var frame = fiber.CurrentFrame;

			DiligentValue result = DiligentValue.Null;

			bool hasResult = i.A.Kind == EDiligentOperandKind.Slot;

			if (hasResult)
				result = fiber.CurrentSlots[i.A.Value];

			// Last frame: this fiber is done. Leave the frame intact (the
			// machine captures slot 0 as the exit code) and stash the result
			// into slot 0 so RET-with-value at frame 0 reports correctly.
			if (fiber.FrameCount <= 1)
			{
				if (hasResult && i.A.Value != 0 && fiber.CurrentSlots != null && fiber.CurrentSlots.Length > 0)
					fiber.CurrentSlots[0] = result;

				fiber.State = EDiligentFiberState.Dead;

				return EDiligentHandlerResult.Halt;
			}

			int returnSlot = frame.ReturnSlot;

			fiber.PopFrame();

			if (hasResult && returnSlot >= 0)
				fiber.CurrentSlots[returnSlot] = result;

			fiber.PC = frame.ReturnPC;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult Yield(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Yield;
		}

		#endregion

		#region Constants & moves

		private static EDiligentHandlerResult LdNull(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, DiligentValue.Null);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdConst(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, ctx.ConstantPool[i.B.Value]);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, DiligentValue.FromInt(i.B.Value));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdStr(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ctx.ConstantPool[i.B.Value];

			if (value.Kind != EDiligentValueKind.String)
				throw ctx.Fault($"CONST #{i.B.Value} IS NOT A STRING (kind: {value.Kind})");

			WriteSlot(ctx, i.A.Value, value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult Mov(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, ReadSlot(ctx, i.B.Value));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdGlob(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var binding = ctx.Machine.GlobalBindings[i.B.Value];

			WriteSlot(ctx, i.A.Value,
				binding != null ? binding.Read() : ctx.Globals[i.B.Value]);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult StGlob(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var binding = ctx.Machine.GlobalBindings[i.A.Value];

			if (binding != null)
			{
				if (binding.ReadOnly)
					throw ctx.Fault($"VARIABLE '{binding.Name}' IS READ-ONLY");

				binding.Write(ReadSlot(ctx, i.B.Value), ctx.Conversions);
			}
			else
			{
				ctx.Globals[i.A.Value] = ReadSlot(ctx, i.B.Value);
			}

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdList(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, DiligentValue.FromList(new DiligentList()));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdFunc(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromFunction(new DiligentScriptFunctionRef(i.B.Value)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdBind(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value, DiligentValue.FromBinding(i.B.Value));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LdType(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			string typeName = ReadPoolString(ctx, i.B.Value);

			if (!ctx.Machine.TypeRegistry.TryResolve(typeName, out var type))
				throw ctx.Fault($"UNKNOWN TYPE (not in registry): {typeName}");

			WriteSlot(ctx, i.A.Value, DiligentValue.FromType(type));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Arithmetic

		private static EDiligentHandlerResult BinaryInt(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<long, long, long> op)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromInt((int)op(ReadInteger(ctx, lhs), ReadInteger(ctx, rhs))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult BinaryLong(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<long, long, long> op)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			if (lhs.Kind != EDiligentValueKind.Long)
				throw ExpectKind(ctx, lhs, EDiligentValueKind.Long);

			if (rhs.Kind != EDiligentValueKind.Long)
				throw ExpectKind(ctx, rhs, EDiligentValueKind.Long);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromLong(op(lhs.Numeric, rhs.Numeric)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult BinaryFloat(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<double, double, double> op)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromFloat(op(ReadFloat(ctx, lhs), ReadFloat(ctx, rhs))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		/// <summary>Generic numeric binary op with promotion (Int&lt;Long&lt;Float).
		/// String+string goes to <paramref name="stringOp"/> (ADD only).</summary>
		private static EDiligentHandlerResult BinaryGen(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<long, long, long> intOp,
			Func<double, double, double> floatOp,
			Func<string, string, DiligentValue> stringOp = null)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			if (stringOp != null
				&& lhs.Kind == EDiligentValueKind.String
				&& rhs.Kind == EDiligentValueKind.String)
			{
				WriteSlot(ctx, i.A.Value,
					stringOp(lhs.Ref as string, rhs.Ref as string));

				ctx.Fiber.PC++;

				return EDiligentHandlerResult.Advance;
			}

			if (!ctx.Conversions.TryPromoteNumeric(ref lhs, ref rhs))
				throw ctx.Fault($"ARITHMETIC ON NON-NUMERIC VALUES: {lhs.Kind}, {rhs.Kind}");

			if (lhs.Kind == EDiligentValueKind.Float)
				WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(floatOp(lhs.Real, rhs.Real)));
			else
				WriteSlot(ctx, i.A.Value,
					lhs.Kind == EDiligentValueKind.Long
						? DiligentValue.FromLong(intOp(lhs.Numeric, rhs.Numeric))
						: DiligentValue.FromInt((int)intOp(lhs.Numeric, rhs.Numeric)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult AddGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, (a, b) => a + b, (a, b) => a + b,
				(a, b) => DiligentValue.FromString(a + b));

		private static EDiligentHandlerResult AddInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryInt(ref i, ctx, (a, b) => a + b);

		private static EDiligentHandlerResult AddLong(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryLong(ref i, ctx, (a, b) => a + b);

		private static EDiligentHandlerResult AddFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryFloat(ref i, ctx, (a, b) => a + b);

		private static EDiligentHandlerResult SubGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, (a, b) => a - b, (a, b) => a - b);

		private static EDiligentHandlerResult SubInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryInt(ref i, ctx, (a, b) => a - b);

		private static EDiligentHandlerResult SubLong(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryLong(ref i, ctx, (a, b) => a - b);

		private static EDiligentHandlerResult SubFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryFloat(ref i, ctx, (a, b) => a - b);

		private static EDiligentHandlerResult MulGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, (a, b) => a * b, (a, b) => a * b);

		private static EDiligentHandlerResult MulInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryInt(ref i, ctx, (a, b) => a * b);

		private static EDiligentHandlerResult MulLong(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryLong(ref i, ctx, (a, b) => a * b);

		private static EDiligentHandlerResult MulFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryFloat(ref i, ctx, (a, b) => a * b);

		private static EDiligentHandlerResult DivGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, (a, b) => a / b, (a, b) => a / b);

		private static EDiligentHandlerResult DivFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryFloat(ref i, ctx, (a, b) => a / b);

		private static EDiligentHandlerResult IDivGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var rhs = ReadSlot(ctx, i.C.Value);

			if (rhs.IsNumeric && rhs.Numeric == 0 && rhs.Kind != EDiligentValueKind.Float)
				throw ctx.Fault("DIVISION BY ZERO");

			return BinaryGen(ref i, ctx, (a, b) => a / b, (a, b) => Math.Truncate(a / b));
		}

		private static EDiligentHandlerResult IDivInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var rhs = ReadSlot(ctx, i.C.Value);

			if (ReadInteger(ctx, rhs) == 0)
				throw ctx.Fault("DIVISION BY ZERO");

			return BinaryInt(ref i, ctx, (a, b) => a / b);
		}

		private static EDiligentHandlerResult ModGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, (a, b) => a % b, (a, b) => a % b);

		private static EDiligentHandlerResult ModInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryInt(ref i, ctx, (a, b) => a % b);

		private static EDiligentHandlerResult ModFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryFloat(ref i, ctx, (a, b) => a % b);

		private static EDiligentHandlerResult PowGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx,
				(a, b) => (long)Math.Pow(a, b),
				Math.Pow);

		private static EDiligentHandlerResult UnaryGen(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<long, long> intOp,
			Func<double, double> floatOp)
		{
			var value = ReadSlot(ctx, i.B.Value);

			switch (value.Kind)
			{
				case EDiligentValueKind.Int:
					WriteSlot(ctx, i.A.Value, DiligentValue.FromInt((int)intOp(value.Numeric)));
					break;

				case EDiligentValueKind.Long:
					WriteSlot(ctx, i.A.Value, DiligentValue.FromLong(intOp(value.Numeric)));
					break;

				case EDiligentValueKind.Float:
					WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(floatOp(value.Real)));
					break;

				default:
					throw ctx.Fault($"UNARY ARITHMETIC ON NON-NUMERIC VALUE: {value.Kind}");
			}

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult NegGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> UnaryGen(ref i, ctx, a => -a, a => -a);

		private static EDiligentHandlerResult NegInt(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromInt((int)-ReadInteger(ctx, value)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult NegFloat(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(-ReadFloat(ctx, value)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult AbsGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> UnaryGen(ref i, ctx, Math.Abs, Math.Abs);

		private static EDiligentHandlerResult CeilOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(Math.Ceiling(ReadFloat(ctx, value))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult FloorOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(Math.Floor(ReadFloat(ctx, value))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult RoundOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromFloat(Math.Round(ReadFloat(ctx, value))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult MinGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, Math.Min, Math.Min);

		private static EDiligentHandlerResult MaxGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BinaryGen(ref i, ctx, Math.Max, Math.Max);

		private static EDiligentHandlerResult ClampGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			// B = first of 3 consecutive slots: value, min, max.
			var value = ReadSlot(ctx, i.B.Value);
			var min = ReadSlot(ctx, i.B.Value + 1);
			var max = ReadSlot(ctx, i.B.Value + 2);

			if (!ctx.Conversions.TryPromoteNumeric(ref value, ref min)
				|| !ctx.Conversions.TryPromoteNumeric(ref value, ref max))
				throw ctx.Fault("CLAMP ON NON-NUMERIC VALUES");

			if (value.Kind == EDiligentValueKind.Float)
			{
				WriteSlot(ctx, i.A.Value,
					DiligentValue.FromFloat(Math.Min(Math.Max(value.Real, min.Real), max.Real)));
			}
			else
			{
				long clamped = Math.Min(Math.Max(value.Numeric, min.Numeric), max.Numeric);

				WriteSlot(ctx, i.A.Value,
					value.Kind == EDiligentValueKind.Long
						? DiligentValue.FromLong(clamped)
						: DiligentValue.FromInt((int)clamped));
			}

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Comparison & boolean

		private static int CompareValues(
			DiligentExecutionContext ctx,
			in DiligentValue lhs,
			in DiligentValue rhs)
		{
			if (lhs.Kind == EDiligentValueKind.String && rhs.Kind == EDiligentValueKind.String)
				return string.CompareOrdinal(lhs.Ref as string, rhs.Ref as string);

			var a = lhs;
			var b = rhs;

			if (!ctx.Conversions.TryPromoteNumeric(ref a, ref b))
				throw ctx.Fault($"COMPARISON OF INCOMPARABLE VALUES: {lhs.Kind}, {rhs.Kind}");

			if (a.Kind == EDiligentValueKind.Float)
				return a.Real.CompareTo(b.Real);

			return a.Numeric.CompareTo(b.Numeric);
		}

		private static EDiligentHandlerResult Compare(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<int, bool> verdict)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromBool(verdict(CompareValues(ctx, lhs, rhs))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult EqGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			bool result;

			if (lhs.IsNumeric && rhs.IsNumeric)
				result = CompareValues(ctx, lhs, rhs) == 0;
			else
				result = lhs.Equals(rhs);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromBool(result));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult NeqGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var lhs = ReadSlot(ctx, i.B.Value);
			var rhs = ReadSlot(ctx, i.C.Value);

			bool result;

			if (lhs.IsNumeric && rhs.IsNumeric)
				result = CompareValues(ctx, lhs, rhs) != 0;
			else
				result = !lhs.Equals(rhs);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromBool(result));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LtGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> Compare(ref i, ctx, c => c < 0);

		private static EDiligentHandlerResult LeqGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> Compare(ref i, ctx, c => c <= 0);

		private static EDiligentHandlerResult GtGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> Compare(ref i, ctx, c => c > 0);

		private static EDiligentHandlerResult GeqGen(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> Compare(ref i, ctx, c => c >= 0);

		private static EDiligentHandlerResult NotOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromBool(!ReadBool(ctx, ReadSlot(ctx, i.B.Value))));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult BoolBinary(
			ref DiligentInstruction i,
			DiligentExecutionContext ctx,
			Func<bool, bool, bool> op)
		{
			bool lhs = ReadBool(ctx, ReadSlot(ctx, i.B.Value));
			bool rhs = ReadBool(ctx, ReadSlot(ctx, i.C.Value));

			WriteSlot(ctx, i.A.Value, DiligentValue.FromBool(op(lhs, rhs)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult AndOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BoolBinary(ref i, ctx, (a, b) => a && b);

		private static EDiligentHandlerResult OrOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BoolBinary(ref i, ctx, (a, b) => a || b);

		private static EDiligentHandlerResult XorOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
			=> BoolBinary(ref i, ctx, (a, b) => a ^ b);

		#endregion

		#region Conversion

		private static EDiligentValueKind ParseTargetKind(DiligentExecutionContext ctx, int poolIndex)
		{
			string name = ReadPoolString(ctx, poolIndex);

			switch (name)
			{
				case "int": return EDiligentValueKind.Int;
				case "long": return EDiligentValueKind.Long;
				case "float": return EDiligentValueKind.Float;
				case "bool": return EDiligentValueKind.Bool;
				case "string": return EDiligentValueKind.String;
			}

			throw ctx.Fault($"UNKNOWN CONVERSION TARGET KIND: {name}");
		}

		private static EDiligentHandlerResult ConvOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var source = ReadSlot(ctx, i.B.Value);

			var targetKind = ParseTargetKind(ctx, i.C.Value);

			if (!ctx.Conversions.TryConvert(source, targetKind, out var result))
				throw ctx.Fault($"CANNOT CONVERT {source.Kind} TO {targetKind} (value: {source})");

			WriteSlot(ctx, i.A.Value, result);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult TryConvOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var source = ReadSlot(ctx, i.B.Value);

			var targetKind = ParseTargetKind(ctx, i.C.Value);

			if (!ctx.Conversions.TryConvert(source, targetKind, out var result))
				result = DiligentValue.Null;

			WriteSlot(ctx, i.A.Value, result);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult TypeOfOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);

			Type type;

			switch (value.Kind)
			{
				case EDiligentValueKind.Null: type = null; break;
				case EDiligentValueKind.Bool: type = typeof(bool); break;
				case EDiligentValueKind.Int: type = typeof(int); break;
				case EDiligentValueKind.Long: type = typeof(long); break;
				case EDiligentValueKind.Float: type = typeof(double); break;
				case EDiligentValueKind.String: type = typeof(string); break;
				case EDiligentValueKind.List: type = typeof(DiligentList); break;
				default: type = value.Ref?.GetType(); break;
			}

			WriteSlot(ctx, i.A.Value,
				type != null ? DiligentValue.FromType(type) : DiligentValue.Null);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult IsOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var value = ReadSlot(ctx, i.B.Value);
			var typeValue = ReadSlot(ctx, i.C.Value);

			if (typeValue.Kind != EDiligentValueKind.Type || !(typeValue.Ref is Type type))
				throw ExpectKind(ctx, typeValue, EDiligentValueKind.Type);

			bool result = value.Ref != null && type.IsInstanceOfType(value.Ref);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromBool(result));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Script-function calls

		private static EDiligentHandlerResult SCall(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var fiber = ctx.Fiber;

			if (ctx.Options.MaxCallDepth > 0
				&& fiber.FrameCount >= ctx.Options.MaxCallDepth)
				throw ctx.Fault($"MAX CALL DEPTH EXCEEDED ({ctx.Options.MaxCallDepth})");

			// ABI: args are the consecutive caller slots starting at C, copied
			// into callee slots 0..arity-1 (per-function arity from metadata).
			var callerSlots = fiber.CurrentSlots;

			int argBase = i.C.Value;

			int arity = ctx.Program.Metadata.GetFunctionArity(i.B.Value, ctx.Program.EntryArity);

			int returnPC = fiber.PC + 1;

			fiber.PushFrame(ctx.Program.RequiredSlots, returnPC, i.A.Value);

			var calleeSlots = fiber.CurrentSlots;

			for (int a = 0; a < arity; a++)
				calleeSlots[a] = callerSlots[argBase + a];

			fiber.PC = i.B.Value;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Host calls

		/// <summary>Collect args from consecutive frame slots into the machine's
		/// reusable buffer (zero steady-state allocation for ≤ buffer size).</summary>
		private static DiligentValue[] CollectArgs(
			DiligentExecutionContext ctx,
			int argBase,
			int argCount)
		{
			var buffer = ctx.ArgsBuffer;

			if (buffer.Length < argCount)
				buffer = ctx.GrowArgsBuffer(argCount);

			var slots = ctx.Fiber.CurrentSlots;

			for (int a = 0; a < argCount; a++)
				buffer[a] = slots[argBase + a];

			return buffer;
		}

		private static EDiligentHandlerResult Call(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var binding = ctx.Machine.Bindings.GetFunction(i.B.Value);

			var fiber = ctx.Fiber;

			if (binding.IsAsync)
			{
				// Fire-and-forget: invoke async, discard result, log faults.
				var fireArgs = CopyArgs(ctx, i.C.Value, binding.Arity);

				if (binding.MainThreadOnly)
				{
					// Must run on the caller's (main) thread: Unity-API-bound
					// hosts. Their continuations need the main thread to pump
					// them — that's inherent to main-thread bindings.
					var _ = FireAndForget(ctx, binding, fireArgs);
				}
				else
				{
					// Run on the thread pool: the bound async lambda captures
					// no synchronization context there, so its continuations
					// never starve behind a main thread blocked in Run()/SpinWait
					// (Unity EditMode deadlock).
					var _ = System.Threading.Tasks.Task.Run(() => FireAndForget(ctx, binding, fireArgs));
				}

				WriteSlot(ctx, i.A.Value, DiligentValue.Null);

				fiber.PC++;

				return EDiligentHandlerResult.Advance;
			}

			var args = CollectArgs(ctx, i.C.Value, binding.Arity);

			try
			{
				WriteSlot(ctx, i.A.Value, binding.Invoke(ctx, args, binding.Arity));
			}
			catch (Exception exception)
			{
				throw ctx.Fault(
					$"CALL '{binding.Name}' FAILED: {exception.GetType().Name}: {exception.Message}");
			}

			fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult CallAsync(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("AWAIT DISABLED BY PROCESS OPTIONS");

			var binding = ctx.Machine.Bindings.GetFunction(i.B.Value);

			if (!binding.IsAsync)
				throw ctx.Fault($"CALLA ON NON-ASYNC BINDING '{binding.Name}'");

			var fiber = ctx.Fiber;

			// Async path: args must outlive the tick — copy (documented
			// allocation point).
			var args = CopyArgs(ctx, i.C.Value, binding.Arity);

			System.Threading.Tasks.Task<DiligentValue> task;

			try
			{
				task = binding.InvokeAsync(ctx, args, binding.Arity);
			}
			catch (Exception exception)
			{
				throw ctx.Fault(
					$"CALLA '{binding.Name}' FAILED TO START: {exception.GetType().Name}: {exception.Message}");
			}

			fiber.PC++;

			ctx.Machine.SuspendFiber(fiber,
				new DiligentTaskResumption(task, i.A.Value));

			return EDiligentHandlerResult.Suspend;
		}

		private static EDiligentHandlerResult Invoke(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var fn = ReadSlot(ctx, i.B.Value);

			if (fn.Kind != EDiligentValueKind.Function)
				throw ExpectKind(ctx, fn, EDiligentValueKind.Function);

			// Script function reference → SCALL path.
			if (fn.Ref is DiligentScriptFunctionRef scriptRef)
			{
				var fiber = ctx.Fiber;

				if (ctx.Options.MaxCallDepth > 0
					&& fiber.FrameCount >= ctx.Options.MaxCallDepth)
					throw ctx.Fault($"MAX CALL DEPTH EXCEEDED ({ctx.Options.MaxCallDepth})");

				var callerSlots = fiber.CurrentSlots;

				int argBase = i.C.Value;

				int arity = ctx.Program.Metadata.GetFunctionArity(scriptRef.Address, ctx.Program.EntryArity);

				int returnPC = fiber.PC + 1;

				fiber.PushFrame(ctx.Program.RequiredSlots, returnPC, i.A.Value);

				var calleeSlots = fiber.CurrentSlots;

				for (int a = 0; a < arity; a++)
					calleeSlots[a] = callerSlots[argBase + a];

				fiber.PC = scriptRef.Address;

				return EDiligentHandlerResult.Advance;
			}

			// Host binding id → CALL/CALLA semantics.
			var bindingCall = DiligentInstruction.Make(
				EDiligentOpcode.CALL,
				i.A,
				DiligentOperand.Binding((int)fn.Numeric),
				i.C);

			var binding = ctx.Machine.Bindings.GetFunction((int)fn.Numeric);

			return binding.IsAsync
				? CallAsync(ref bindingCall, ctx)
				: Call(ref bindingCall, ctx);
		}

		private static DiligentValue[] CopyArgs(
			DiligentExecutionContext ctx,
			int argBase,
			int argCount)
		{
			var args = new DiligentValue[argCount];

			var slots = ctx.Fiber.CurrentSlots;

			for (int a = 0; a < argCount; a++)
				args[a] = slots[argBase + a];

			return args;
		}

		private static async System.Threading.Tasks.Task FireAndForget(
			DiligentExecutionContext ctx,
			DiligentFunctionBinding binding,
			DiligentValue[] args)
		{
			try
			{
				await binding.InvokeAsync(ctx, args, binding.Arity).ConfigureAwait(false);
			}
			catch (Exception exception)
			{
				ctx.Logger?.LogError(
					$"[DiligentVM] FIRE-AND-FORGET '{binding.Name}' FAULTED: {exception.Message}");
			}
		}

		#endregion

		#region Async

		private static EDiligentHandlerResult Wait(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("WAIT/AWAIT DISABLED BY PROCESS OPTIONS");

			long durationMs = ReadInteger(ctx, ReadSlot(ctx, i.A.Value));

			ctx.Fiber.PC++;

			if (durationMs <= 0)
				return EDiligentHandlerResult.Yield; // WAIT 0 ≡ YIELD

			ctx.Machine.SuspendFiber(ctx.Fiber,
				new DiligentTimerResumption(ctx.Machine.Clock.NowMs + durationMs));

			return EDiligentHandlerResult.Suspend;
		}

		#endregion

		#region Fibers

		private static EDiligentHandlerResult FSpawn(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("FSPAWN DISABLED BY PROCESS OPTIONS");

			// Async function hot-start: spawn a sibling fiber at the function
			// address, copying args (argBase.., per-function arity) into its frame.
			var callerSlots = ctx.Fiber.CurrentSlots;

			int argBase = i.C.Value;

			int arity = ctx.Program.Metadata.GetFunctionArity(i.B.Value, ctx.Program.EntryArity);

			var args = new DiligentValue[arity];

			for (int a = 0; a < arity; a++)
				args[a] = callerSlots[argBase + a];

			var spawned = ctx.Machine.SpawnFiber(i.B.Value, args);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromFiber(spawned.Id));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Objects

		private static DiligentScriptObject ReadObject(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.Object || !(value.Ref is DiligentScriptObject obj))
				throw ctx.Fault($"EXPECTED SCRIPT OBJECT, GOT {value.Kind}");

			return obj;
		}

		private static EDiligentHandlerResult NewObj(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			int shapeId = i.B.Value;

			var shapes = ctx.Program.Metadata.DeclaredShapes;

			if (shapeId < 0 || shapeId >= shapes.Length)
				throw ctx.Fault($"SHAPE ID {shapeId} OUT OF RANGE (shapes: {shapes.Length})");

			var shape = shapes[shapeId];

			var members = new DiligentValue[shape.FieldCount];

			Array.Copy(shape.Defaults, members, shape.Defaults.Length);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromObject(new DiligentScriptObject(shapeId, members)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult GetProp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var obj = ReadObject(ctx, ReadSlot(ctx, i.B.Value));

			int member = i.C.Value;

			if (member < 0 || member >= obj.MemberCount)
				throw ctx.Fault($"MEMBER INDEX {member} OUT OF RANGE (members: {obj.MemberCount})");

			WriteSlot(ctx, i.A.Value, obj[member]);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult SetProp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var obj = ReadObject(ctx, ReadSlot(ctx, i.A.Value));

			int member = i.B.Value;

			if (member < 0 || member >= obj.MemberCount)
				throw ctx.Fault($"MEMBER INDEX {member} OUT OF RANGE (members: {obj.MemberCount})");

			obj[member] = ReadSlot(ctx, i.C.Value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult HasProp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var obj = ReadObject(ctx, ReadSlot(ctx, i.B.Value));

			int member = i.C.Value;

			WriteSlot(ctx, i.A.Value,
				DiligentValue.FromBool(member >= 0 && member < obj.MemberCount));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Events

		private static EDiligentHandlerResult On(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var binding = ctx.Machine.ResolveEvent(i.A.Value);

			ctx.Machine.RegisterEventHandler(binding.Id, i.B.Value, i.C.Value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult Off(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var binding = ctx.Machine.ResolveEvent(i.A.Value);

			ctx.Machine.UnregisterEventHandler(binding.Id, i.B.Value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult AwaitEvent(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("AWAIT DISABLED BY PROCESS OPTIONS");

			var binding = ctx.Machine.ResolveEvent(i.B.Value);

			var fiber = ctx.Fiber;

			fiber.PC++;

			ctx.Machine.SuspendFiber(fiber,
				new DiligentEventResumption(binding.Id, i.A.Value, binding.PayloadArity));

			return EDiligentHandlerResult.Suspend;
		}

		private static EDiligentHandlerResult Await(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("AWAIT DISABLED BY PROCESS OPTIONS");

			var awaitable = ReadSlot(ctx, i.B.Value);

			var fiber = ctx.Fiber;

			switch (awaitable.Kind)
			{
				case EDiligentValueKind.Event:
				{
					var binding = ctx.Machine.ResolveEvent((int)awaitable.Numeric);

					fiber.PC++;

					ctx.Machine.SuspendFiber(fiber,
						new DiligentEventResumption(binding.Id, i.A.Value, binding.PayloadArity));

					return EDiligentHandlerResult.Suspend;
				}

				case EDiligentValueKind.Handle:
				{
					var child = RequireChild(ctx, (int)awaitable.Numeric);

					if (child.Status == EDiligentExecutionStatus.Finished
						|| child.Status == EDiligentExecutionStatus.Faulted)
					{
						WriteSlot(ctx, i.A.Value, child.ExitCode);

						fiber.PC++;

						return EDiligentHandlerResult.Advance;
					}

					fiber.PC++;

					ctx.Machine.SuspendFiber(fiber,
						new DiligentJoinResumption(child, i.A.Value));

					return EDiligentHandlerResult.Suspend;
				}

				case EDiligentValueKind.Fiber:
				{
					int fiberId = (int)awaitable.Numeric;

					if (!ctx.Machine.TryGetFiber(fiberId, out _))
					{
						// Already finished — resume immediately with Null.
						WriteSlot(ctx, i.A.Value, DiligentValue.Null);

						fiber.PC++;

						return EDiligentHandlerResult.Advance;
					}

					fiber.PC++;

					ctx.Machine.SuspendFiber(fiber,
						new DiligentFiberJoinResumption(ctx.Machine, fiberId, i.A.Value));

					return EDiligentHandlerResult.Suspend;
				}

				default:
					throw ctx.Fault($"AWAIT ON NON-AWAITABLE KIND: {awaitable.Kind}");
			}
		}

		private static EDiligentHandlerResult Emit(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowEmit)
				throw ctx.Fault("EMIT DISABLED BY PROCESS OPTIONS");

			var binding = ctx.Machine.ResolveEvent(i.A.Value);

			int arity = i.C.Value;

			if (arity != binding.PayloadArity)
				throw ctx.Fault(
					$"EMIT '{binding.Name}' ARITY MISMATCH: binding expects {binding.PayloadArity}, got {arity}");

			var payload = DiligentEventPayload.Empty;

			if (arity > 0)
			{
				var slots = ctx.Fiber.CurrentSlots;

				int argBase = i.B.Value;

				var a0 = slots[argBase];

				if (arity == 1)
				{
					payload = DiligentEventPayload.Of(a0);
				}
				else
				{
					var a1 = slots[argBase + 1];

					payload = arity == 2
						? DiligentEventPayload.Of(a0, a1)
						: DiligentEventPayload.Of(a0, a1, slots[argBase + 2]);
				}
			}

			binding.Raise(payload);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Processes

		private static int ReadHandle(DiligentExecutionContext ctx, in DiligentValue value)
		{
			if (value.Kind != EDiligentValueKind.Handle)
				throw ExpectKind(ctx, value, EDiligentValueKind.Handle);

			return (int)value.Numeric;
		}

		private static DiligentStackMachine RequireChild(DiligentExecutionContext ctx, int handle)
		{
			var host = ctx.Machine.Host;

			if (host == null)
				throw ctx.Fault("PROCESS OPCODES REQUIRE A HOST");

			if (!host.TryGetProcess(handle, out var child))
				throw ctx.Fault($"NO PROCESS WITH HANDLE {handle}");

			return child;
		}

		private static EDiligentHandlerResult Spawn(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowSpawn)
				throw ctx.Fault("SPAWN DISABLED BY PROCESS OPTIONS");

			var host = ctx.Machine.Host;

			if (host == null)
				throw ctx.Fault("SPAWN REQUIRES A HOST");

			string programName = ReadPoolString(ctx, i.B.Value);

			var child = host.SpawnChild(ctx.Machine, programName);

			if (child == null)
				throw ctx.Fault($"UNKNOWN PROGRAM: {programName}");

			WriteSlot(ctx, i.A.Value, DiligentValue.FromHandle(child.Handle));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PStart(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value))).Resume();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PPause(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value))).Pause();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PResume(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value))).Resume();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PStop(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value))).Stop();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PStep(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var child = RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value)));

			int budget = (int)ReadInteger(ctx, ReadSlot(ctx, i.B.Value));

			bool wasPaused = child.Status == EDiligentExecutionStatus.Paused;

			if (wasPaused)
				child.Resume();

			child.Tick(budget);

			if (wasPaused && child.Status == EDiligentExecutionStatus.Running)
				child.Pause();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PJoin(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ctx.Options.AllowAwait)
				throw ctx.Fault("AWAIT DISABLED BY PROCESS OPTIONS");

			var child = RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.B.Value)));

			var fiber = ctx.Fiber;

			if (child.Status == EDiligentExecutionStatus.Finished
				|| child.Status == EDiligentExecutionStatus.Faulted)
			{
				WriteSlot(ctx, i.A.Value, child.ExitCode);

				fiber.PC++;

				return EDiligentHandlerResult.Advance;
			}

			fiber.PC++;

			ctx.Machine.SuspendFiber(fiber,
				new DiligentJoinResumption(child, i.A.Value));

			return EDiligentHandlerResult.Suspend;
		}

		private static EDiligentHandlerResult PStatus(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var child = RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.B.Value)));

			WriteSlot(ctx, i.A.Value, DiligentValue.FromInt((int)child.Status));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static int FindGlobalSlot(DiligentExecutionContext ctx, DiligentStackMachine child, string name)
		{
			var names = child.Program.GlobalNames;

			for (int g = 0; g < names.Length; g++)
			{
				if (names[g] == name)
					return g;
			}

			throw ctx.Fault($"CHILD {child.Handle} HAS NO GLOBAL '{name}'");
		}

		private static EDiligentHandlerResult PSet(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var child = RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.A.Value)));

			string name = ReadPoolString(ctx, i.B.Value);

			int slot = FindGlobalSlot(ctx, child, name);

			var value = ReadSlot(ctx, i.C.Value);

			// Serialized against the child's own Tick (cross-thread safe for
			// pool/dedicated schedulers — Stage 7).
			lock (child.TickSyncRoot)
			{
				var binding = child.GlobalBindings[slot];

				if (binding != null)
					binding.Write(value, ctx.Conversions);
				else
					child.Globals[slot] = value;
			}

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PGet(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var child = RequireChild(ctx, ReadHandle(ctx, ReadSlot(ctx, i.B.Value)));

			string name = ReadPoolString(ctx, i.C.Value);

			int slot = FindGlobalSlot(ctx, child, name);

			DiligentValue value;

			lock (child.TickSyncRoot)
			{
				var binding = child.GlobalBindings[slot];

				value = binding != null ? binding.Read() : child.Globals[slot];
			}

			WriteSlot(ctx, i.A.Value, value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Lists

		private static EDiligentHandlerResult LEnc(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.B.Value));

			WriteSlot(ctx, i.A.Value, DiligentValue.FromInt(list.Count));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static int ReadIndex(
			DiligentExecutionContext ctx,
			in DiligentValue value,
			int count)
		{
			long index = ReadInteger(ctx, value);

			if (index < 0 || index >= count)
				throw ctx.Fault($"LIST INDEX OUT OF RANGE: {index} (count: {count})");

			return (int)index;
		}

		private static EDiligentHandlerResult LGet(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.B.Value));

			int index = ReadIndex(ctx, ReadSlot(ctx, i.C.Value), list.Count);

			WriteSlot(ctx, i.A.Value, list[index]);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LSet(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.A.Value));

			int index = ReadIndex(ctx, ReadSlot(ctx, i.B.Value), list.Count);

			list[index] = ReadSlot(ctx, i.C.Value);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LPush(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.A.Value));

			if (ctx.Options.MaxListLength > 0
				&& list.Count >= ctx.Options.MaxListLength)
				throw ctx.Fault($"MAX LIST LENGTH EXCEEDED ({ctx.Options.MaxListLength})");

			list.Push(ReadSlot(ctx, i.B.Value));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LPop(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.B.Value));

			if (list.Count == 0)
				throw ctx.Fault("POP FROM EMPTY LIST");

			WriteSlot(ctx, i.A.Value, list.Pop());

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LIns(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.A.Value));

			long index = ReadInteger(ctx, ReadSlot(ctx, i.B.Value));

			if (index < 0 || index > list.Count)
				throw ctx.Fault($"LIST INSERT INDEX OUT OF RANGE: {index} (count: {list.Count})");

			list.InsertAt((int)index, ReadSlot(ctx, i.C.Value));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LRem(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var list = ReadList(ctx, ReadSlot(ctx, i.A.Value));

			int index = ReadIndex(ctx, ReadSlot(ctx, i.B.Value), list.Count);

			list.RemoveAt(index);

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LClr(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ReadList(ctx, ReadSlot(ctx, i.A.Value)).Clear();

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult LCat(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			var lhs = ReadList(ctx, ReadSlot(ctx, i.B.Value));
			var rhs = ReadList(ctx, ReadSlot(ctx, i.C.Value));

			var result = new DiligentList(lhs.Count + rhs.Count);

			foreach (var value in lhs.Items)
				result.Push(value);

			foreach (var value in rhs.Items)
				result.Push(value);

			WriteSlot(ctx, i.A.Value, DiligentValue.FromList(result));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion

		#region Diagnostics

		private static EDiligentHandlerResult Print(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			ctx.Logger?.Log(ctx.Conversions.ToStringValue(ReadSlot(ctx, i.A.Value)));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult PrintF(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			string format = ReadPoolString(ctx, i.A.Value);

			int argBase = i.B.Value;

			int arity = i.C.Value;

			var args = new object[arity];

			var slots = ctx.Fiber.CurrentSlots;

			for (int a = 0; a < arity; a++)
			{
				var value = slots[argBase + a];

				args[a] = value.Kind == EDiligentValueKind.String
					? value.Ref
					: (object)ctx.Conversions.ToStringValue(value);
			}

			ctx.Logger?.Log(string.Format(format, args));

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult AssertOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (!ReadBool(ctx, ReadSlot(ctx, i.A.Value)))
				throw ctx.Fault($"ASSERTION FAILED: {ReadPoolString(ctx, i.B.Value)}");

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		private static EDiligentHandlerResult TraceOp(ref DiligentInstruction i, DiligentExecutionContext ctx)
		{
			if (ctx.Options.TraceInstructions)
				ctx.Logger?.Log($"[TRACE] {ReadPoolString(ctx, i.A.Value)}");

			ctx.Fiber.PC++;

			return EDiligentHandlerResult.Advance;
		}

		#endregion
	}
}
