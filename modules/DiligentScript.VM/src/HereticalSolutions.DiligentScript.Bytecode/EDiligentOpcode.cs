namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Bytecode opcodes (format version 1). Values are FROZEN within a format
	/// version — new core opcodes only append in free reserved ranges.
	/// 0x8000–0xFFFF is the permanently reserved custom range (user/host
	/// opcodes registered via the dispatch table; never assigned by core).
	/// </summary>
	public enum EDiligentOpcode : ushort
	{
		#region Core flow (0x000–0x00F)

		NOP = 0x000,
		HALT = 0x001,
		FAULT = 0x002,
		JMP = 0x003,
		JMPIF = 0x004,
		JMPNIF = 0x005,
		RET = 0x006,
		YIELD = 0x007,

		#endregion

		#region Constants & moves (0x010–0x02F)

		LDNULL = 0x010,
		LDCONST = 0x011,
		LDI = 0x012,
		LDSTR = 0x013,
		MOV = 0x014,
		LDGLOB = 0x015,
		STGLOB = 0x016,
		LDUP = 0x017,
		LDTYPE = 0x018,
		LDLIST = 0x019,
		LDFUNC = 0x01A,
		LDBIND = 0x01B,

		#endregion

		#region Arithmetic (0x030–0x04F)

		ADD = 0x030,
		ADD_I = 0x031,
		ADD_L = 0x032,
		ADD_F = 0x033,

		SUB = 0x034,
		SUB_I = 0x035,
		SUB_L = 0x036,
		SUB_F = 0x037,

		MUL = 0x038,
		MUL_I = 0x039,
		MUL_L = 0x03A,
		MUL_F = 0x03B,

		DIV = 0x03C,
		DIV_F = 0x03D,
		IDIV = 0x03E,
		IDIV_I = 0x03F,

		MOD = 0x040,
		MOD_I = 0x041,
		MOD_F = 0x042,
		POW = 0x043,
		NEG = 0x044,
		NEG_I = 0x045,
		NEG_F = 0x046,

		ABS = 0x047,
		CEIL = 0x048,
		FLOOR = 0x049,
		ROUND = 0x04A,
		MIN = 0x04B,
		MAX = 0x04C,
		CLAMP = 0x04D,

		#endregion

		#region Comparison & boolean (0x050–0x05F)

		EQ = 0x050,
		NEQ = 0x051,
		LT = 0x052,
		LEQ = 0x053,
		GT = 0x054,
		GEQ = 0x055,
		NOT = 0x056,
		AND = 0x057,
		OR = 0x058,
		XOR = 0x059,

		#endregion

		#region Conversion (0x060–0x07F)

		CONV = 0x060,
		TRYCONV = 0x061,
		TYPEOF = 0x062,
		IS = 0x063,

		#endregion

		#region Calls & functions (0x080–0x09F)

		CALL = 0x080,
		CALLA = 0x081,
		SCALL = 0x082,
		INVOKE = 0x083,

		#endregion

		#region Objects / members / lists (0x0A0–0x0BF)

		NEWOBJ = 0x0A0,
		GETPROP = 0x0A1,
		SETPROP = 0x0A2,
		HASPROP = 0x0A3,

		LENC = 0x0B0,
		LGET = 0x0B1,
		LSET = 0x0B2,
		LPUSH = 0x0B3,
		LPOP = 0x0B4,
		LINS = 0x0B5,
		LREM = 0x0B6,
		LCLR = 0x0B7,
		LCAT = 0x0B8,

		#endregion

		#region Events & async (0x0C0–0x0DF)

		ON = 0x0C0,
		OFF = 0x0C1,
		AWAITEVT = 0x0C2,
		EMIT = 0x0C3,
		WAIT = 0x0C4,
		AWAIT = 0x0C5,
		FSPAWN = 0x0C6,

		#endregion

		#region Processes (0x0E0–0x0FF)

		SPAWN = 0x0E0,
		PSTART = 0x0E1,
		PPAUSE = 0x0E2,
		PRESUME = 0x0E3,
		PSTOP = 0x0E4,
		PSTEP = 0x0E5,
		PJOIN = 0x0E6,
		PSTATUS = 0x0E7,
		PSET = 0x0E8,
		PGET = 0x0E9,

		#endregion

		#region Diagnostics (0x100–0x10F)

		PRINT = 0x100,
		PRINTF = 0x101,
		ASSERT = 0x102,
		TRACE = 0x103,
		DBGHOOK = 0x104,

		#endregion

		// 0x110–0x7FFF reserved for future core versions (append-only).
		// 0x8000–0xFFFF custom range — see DiligentOpcodeTable.RegisterCustom.
	}
}
