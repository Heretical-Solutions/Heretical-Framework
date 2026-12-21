using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Normative operand signature of every core opcode: the expected kind of
	/// operands A, B, C (None = unused). Drives load-time verification and the
	/// builder's emission checks.
	/// </summary>
	public static class DiligentOpcodeSignatures
	{
		public readonly struct Signature
		{
			public readonly EDiligentOperandKind A;

			public readonly EDiligentOperandKind B;

			public readonly EDiligentOperandKind C;

			public Signature(
				EDiligentOperandKind a,
				EDiligentOperandKind b,
				EDiligentOperandKind c)
			{
				A = a;

				B = b;

				C = c;
			}
		}

		private const EDiligentOperandKind _ = EDiligentOperandKind.None;
		private const EDiligentOperandKind S = EDiligentOperandKind.Slot;
		private const EDiligentOperandKind G = EDiligentOperandKind.GlobalSlot;
		private const EDiligentOperandKind K = EDiligentOperandKind.Const;
		private const EDiligentOperandKind A = EDiligentOperandKind.Address;
		private const EDiligentOperandKind I = EDiligentOperandKind.InlineInt;
		private const EDiligentOperandKind B_ = EDiligentOperandKind.BindingId;

		private static readonly Dictionary<EDiligentOpcode, Signature> signatures =
			new Dictionary<EDiligentOpcode, Signature>
			{
				// Core flow
				{ EDiligentOpcode.NOP,    new Signature(_, _, _) },
				{ EDiligentOpcode.HALT,   new Signature(_, _, _) },
				{ EDiligentOpcode.FAULT,  new Signature(K, _, _) },
				{ EDiligentOpcode.JMP,    new Signature(A, _, _) },
				{ EDiligentOpcode.JMPIF,  new Signature(A, S, _) },
				{ EDiligentOpcode.JMPNIF, new Signature(A, S, _) },
				{ EDiligentOpcode.RET,    new Signature(_, _, _) }, // A optional slot — verified loosely
				{ EDiligentOpcode.YIELD,  new Signature(_, _, _) },

				// Constants & moves
				{ EDiligentOpcode.LDNULL,  new Signature(S, _, _) },
				{ EDiligentOpcode.LDCONST, new Signature(S, K, _) },
				{ EDiligentOpcode.LDI,     new Signature(S, I, _) },
				{ EDiligentOpcode.LDSTR,   new Signature(S, K, _) },
				{ EDiligentOpcode.MOV,     new Signature(S, S, _) },
				{ EDiligentOpcode.LDGLOB,  new Signature(S, G, _) },
				{ EDiligentOpcode.STGLOB,  new Signature(G, S, _) },
				{ EDiligentOpcode.LDUP,    new Signature(S, _, _) }, // B = upvalue slot — Stage 4+
				{ EDiligentOpcode.LDTYPE,  new Signature(S, K, _) },
				{ EDiligentOpcode.LDLIST,  new Signature(S, _, _) },
				{ EDiligentOpcode.LDFUNC,  new Signature(S, A, _) },
				{ EDiligentOpcode.LDBIND,  new Signature(S, B_, _) },

				// Arithmetic — dst, lhs, rhs / dst, src for unary
				{ EDiligentOpcode.ADD,     new Signature(S, S, S) },
				{ EDiligentOpcode.ADD_I,   new Signature(S, S, S) },
				{ EDiligentOpcode.ADD_L,   new Signature(S, S, S) },
				{ EDiligentOpcode.ADD_F,   new Signature(S, S, S) },
				{ EDiligentOpcode.SUB,     new Signature(S, S, S) },
				{ EDiligentOpcode.SUB_I,   new Signature(S, S, S) },
				{ EDiligentOpcode.SUB_L,   new Signature(S, S, S) },
				{ EDiligentOpcode.SUB_F,   new Signature(S, S, S) },
				{ EDiligentOpcode.MUL,     new Signature(S, S, S) },
				{ EDiligentOpcode.MUL_I,   new Signature(S, S, S) },
				{ EDiligentOpcode.MUL_L,   new Signature(S, S, S) },
				{ EDiligentOpcode.MUL_F,   new Signature(S, S, S) },
				{ EDiligentOpcode.DIV,     new Signature(S, S, S) },
				{ EDiligentOpcode.DIV_F,   new Signature(S, S, S) },
				{ EDiligentOpcode.IDIV,    new Signature(S, S, S) },
				{ EDiligentOpcode.IDIV_I,  new Signature(S, S, S) },
				{ EDiligentOpcode.MOD,     new Signature(S, S, S) },
				{ EDiligentOpcode.MOD_I,   new Signature(S, S, S) },
				{ EDiligentOpcode.MOD_F,   new Signature(S, S, S) },
				{ EDiligentOpcode.POW,     new Signature(S, S, S) },
				{ EDiligentOpcode.NEG,     new Signature(S, S, _) },
				{ EDiligentOpcode.NEG_I,   new Signature(S, S, _) },
				{ EDiligentOpcode.NEG_F,   new Signature(S, S, _) },
				{ EDiligentOpcode.ABS,     new Signature(S, S, _) },
				{ EDiligentOpcode.CEIL,    new Signature(S, S, _) },
				{ EDiligentOpcode.FLOOR,   new Signature(S, S, _) },
				{ EDiligentOpcode.ROUND,   new Signature(S, S, _) },
				{ EDiligentOpcode.MIN,     new Signature(S, S, S) },
				{ EDiligentOpcode.MAX,     new Signature(S, S, S) },
				{ EDiligentOpcode.CLAMP,   new Signature(S, S, _) }, // B = first of 3 consecutive slots

				// Comparison & boolean
				{ EDiligentOpcode.EQ,   new Signature(S, S, S) },
				{ EDiligentOpcode.NEQ,  new Signature(S, S, S) },
				{ EDiligentOpcode.LT,   new Signature(S, S, S) },
				{ EDiligentOpcode.LEQ,  new Signature(S, S, S) },
				{ EDiligentOpcode.GT,   new Signature(S, S, S) },
				{ EDiligentOpcode.GEQ,  new Signature(S, S, S) },
				{ EDiligentOpcode.NOT,  new Signature(S, S, _) },
				{ EDiligentOpcode.AND,  new Signature(S, S, S) },
				{ EDiligentOpcode.OR,   new Signature(S, S, S) },
				{ EDiligentOpcode.XOR,  new Signature(S, S, S) },

				// Conversion
				{ EDiligentOpcode.CONV,    new Signature(S, S, K) },
				{ EDiligentOpcode.TRYCONV, new Signature(S, S, K) },
				{ EDiligentOpcode.TYPEOF,  new Signature(S, S, _) },
				{ EDiligentOpcode.IS,      new Signature(S, S, S) },

				// Calls & functions
				{ EDiligentOpcode.CALL,   new Signature(S, B_, S) },
				{ EDiligentOpcode.CALLA,  new Signature(S, B_, S) },
				{ EDiligentOpcode.SCALL,  new Signature(S, A, S) },
				{ EDiligentOpcode.INVOKE, new Signature(S, S, S) },

				// Objects / members / lists
				{ EDiligentOpcode.NEWOBJ,  new Signature(S, I, _) },
				{ EDiligentOpcode.GETPROP, new Signature(S, S, I) },
				{ EDiligentOpcode.SETPROP, new Signature(S, I, S) },
				{ EDiligentOpcode.HASPROP, new Signature(S, S, I) },

				{ EDiligentOpcode.LENC,  new Signature(S, S, _) },
				{ EDiligentOpcode.LGET,  new Signature(S, S, S) },
				{ EDiligentOpcode.LSET,  new Signature(S, S, S) },
				{ EDiligentOpcode.LPUSH, new Signature(S, S, _) },
				{ EDiligentOpcode.LPOP,  new Signature(S, S, _) },
				{ EDiligentOpcode.LINS,  new Signature(S, S, S) },
				{ EDiligentOpcode.LREM,  new Signature(S, S, _) },
				{ EDiligentOpcode.LCLR,  new Signature(S, _, _) },
				{ EDiligentOpcode.LCAT,  new Signature(S, S, S) },

				// Events & async
				{ EDiligentOpcode.ON,       new Signature(B_, A, I) },
				{ EDiligentOpcode.OFF,      new Signature(B_, A, _) },
				{ EDiligentOpcode.AWAITEVT, new Signature(S, B_, _) },
				{ EDiligentOpcode.EMIT,     new Signature(B_, S, I) },
				{ EDiligentOpcode.WAIT,     new Signature(S, _, _) },
				{ EDiligentOpcode.AWAIT,    new Signature(S, S, _) },
				{ EDiligentOpcode.FSPAWN,   new Signature(S, A, S) },

				// Processes
				{ EDiligentOpcode.SPAWN,   new Signature(S, K, _) },
				{ EDiligentOpcode.PSTART,  new Signature(S, _, _) },
				{ EDiligentOpcode.PPAUSE,  new Signature(S, _, _) },
				{ EDiligentOpcode.PRESUME, new Signature(S, _, _) },
				{ EDiligentOpcode.PSTOP,   new Signature(S, _, _) },
				{ EDiligentOpcode.PSTEP,   new Signature(S, S, _) },
				{ EDiligentOpcode.PJOIN,   new Signature(S, S, _) },
				{ EDiligentOpcode.PSTATUS, new Signature(S, S, _) },
				{ EDiligentOpcode.PSET,    new Signature(S, K, S) },
				{ EDiligentOpcode.PGET,    new Signature(S, S, K) },

				// Diagnostics
				{ EDiligentOpcode.PRINT,   new Signature(S, _, _) },
				{ EDiligentOpcode.PRINTF,  new Signature(K, S, I) },
				{ EDiligentOpcode.ASSERT,  new Signature(S, K, _) },
				{ EDiligentOpcode.TRACE,   new Signature(K, _, _) },
				{ EDiligentOpcode.DBGHOOK, new Signature(_, _, _) },
			};

		/// <summary>
		/// Signature for a core opcode, or null for unknown/custom-range codes.
		/// </summary>
		public static Signature? Get(EDiligentOpcode opcode)
		{
			if (signatures.TryGetValue(opcode, out var signature))
				return signature;

			return null;
		}
	}
}
