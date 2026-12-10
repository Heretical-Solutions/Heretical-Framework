using System;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Post-operation buffer handling flags for block operations.
	/// </summary>
	[Flags]
	public enum EBufferRulesOfOperation
	{
		NONE = 0,

		REWIND_TO_POSITION_AFTER_COMPLETION = 1 << 0,

		REWIND_TO_START_AFTER_COMPLETION = 1 << 1,

		FLUSH_AFTER_COMPLETION = 1 << 2,

		FINALIZE_AFTER_COMPLETION = 1 << 3,

		ADJUST_BUFFER_SIZE_TO_CONTENTS = 1 << 4,

		FAIL_IF_BUFFER_SIZE_MISMATCHED = 1 << 5
	}
}
