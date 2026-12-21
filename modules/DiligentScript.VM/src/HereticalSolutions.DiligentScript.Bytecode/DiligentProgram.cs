namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Immutable compiled program. Freely shareable across processes and
	/// threads (read-only by construction).
	/// </summary>
	public sealed class DiligentProgram
	{
		public const ushort CurrentFormatVersion = 1;

		public DiligentProgram(
			string name,
			ushort formatVersion,
			DiligentInstruction[] code,
			DiligentValue[] constantPool,
			string[] stringTable,
			int requiredSlots,
			int globalSlots,
			DiligentDebugMap debug,
			DiligentProgramMetadata metadata,
			int entryArity = 0,
			string[] globalNames = null)
		{
			Name = name;

			FormatVersion = formatVersion;

			Code = code;

			ConstantPool = constantPool;

			StringTable = stringTable;

			RequiredSlots = requiredSlots;

			GlobalSlots = globalSlots;

			Debug = debug;

			Metadata = metadata;

			EntryArity = entryArity;

			GlobalNames = globalNames ?? new string[0];
		}

		public string Name { get; }

		/// <summary>
		/// Bytecode format version. The loader rejects programs newer than
		/// <see cref="CurrentFormatVersion"/>.
		/// </summary>
		public ushort FormatVersion { get; }

		public DiligentInstruction[] Code { get; }

		/// <summary>
		/// Literal values (bool/int/long/float/string). Strings are interned
		/// (deduped) here at build time.
		/// </summary>
		public DiligentValue[] ConstantPool { get; }

		/// <summary>
		/// Interned identifier strings (event names, global names, type names,
		/// messages). Metadata-level — never resolved by name at runtime.
		/// </summary>
		public string[] StringTable { get; }

		/// <summary>
		/// Frame slot count per call frame (locals + compiler spills).
		/// </summary>
		public int RequiredSlots { get; }

		/// <summary>
		/// Arguments the program (or an entry function) expects in slots 0..n-1.
		/// v1: single-frame programs; richer per-function metadata arrives with
		/// the front-ends.
		/// </summary>
		public int EntryArity { get; }

		/// <summary>
		/// Process global frame slot count.
		/// </summary>
		public int GlobalSlots { get; }

		/// <summary>
		/// Names of global slots (parallel to the global frame, may be shorter
		/// or empty). At load time the machine wires slots with matching host
		/// variable bindings through the binding table.
		/// </summary>
		public string[] GlobalNames { get; }

		public DiligentDebugMap Debug { get; }

		public DiligentProgramMetadata Metadata { get; }
	}
}
