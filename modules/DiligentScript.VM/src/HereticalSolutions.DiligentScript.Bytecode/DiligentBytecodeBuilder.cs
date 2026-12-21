using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript
{
	/// <summary>
	/// Typed fluent codegen for <see cref="DiligentProgram"/>. Labels are
	/// opaque ids resolved at Build; constants/strings dedup on add; operand
	/// kinds are validated against the opcode signatures at emission time —
	/// fail fast at build, never at runtime.
	/// </summary>
	public sealed class DiligentBytecodeBuilder
	{
		private readonly string name;

		private readonly ushort formatVersion;

		private readonly List<DiligentInstruction> code =
			new List<DiligentInstruction>(256);

		private readonly List<DiligentValue> constantPool =
			new List<DiligentValue>(64);

		private readonly Dictionary<DiligentValue, int> constantIndex =
			new Dictionary<DiligentValue, int>();

		private readonly List<string> stringTable =
			new List<string>(32);

		private readonly Dictionary<string, int> stringIndex =
			new Dictionary<string, int>(StringComparer.Ordinal);

		private readonly List<DiligentDebugMap.Entry> debugEntries =
			new List<DiligentDebugMap.Entry>();

		private readonly Dictionary<int, string> labels =
			new Dictionary<int, string>();

		private readonly Dictionary<string, int> labelAddresses =
			new Dictionary<string, int>(StringComparer.Ordinal);

		private readonly List<(int instructionIndex, int operandSlot, string label)> labelPatches =
			new List<(int, int, string)>();

		private int nextLabelId;

		private int maxSlotIndex = -1;

		private int globalSlots;

		private readonly List<string> globalNames = new List<string>();

		private readonly List<string> declaredEvents = new List<string>();

		private readonly List<DiligentShapeInfo> declaredShapes = new List<DiligentShapeInfo>();

		private readonly List<DiligentFunctionInfo> functions = new List<DiligentFunctionInfo>();

		private (string file, int line, int col)? pendingSource;

		public DiligentBytecodeBuilder(
			string name,
			ushort formatVersion = DiligentProgram.CurrentFormatVersion)
		{
			this.name = name;

			this.formatVersion = formatVersion;
		}

		public int InstructionCount => code.Count;

		#region Pools

		public int AddConstant(DiligentValue value)
		{
			if (constantIndex.TryGetValue(value, out int existing))
				return existing;

			int index = constantPool.Count;

			constantPool.Add(value);

			constantIndex.Add(value, index);

			return index;
		}

		public int AddString(string value)
		{
			if (stringIndex.TryGetValue(value, out int existing))
				return existing;

			int index = stringTable.Count;

			stringTable.Add(value);

			stringIndex.Add(value, index);

			return index;
		}

		/// <summary>Intern a string literal into the CONSTANT POOL.</summary>
		public int AddStringConstant(string value)
			=> AddConstant(DiligentValue.FromString(value));

		#endregion

		#region Configuration

		public DiligentBytecodeBuilder SetGlobalSlots(int count)
		{
			globalSlots = count;

			return this;
		}

		/// <summary>Declare a named global slot (wired to a host variable
		/// binding at load when one exists). Returns the slot index.</summary>
		public int DeclareGlobal(string name)
		{
			int index = globalNames.Count;

			globalNames.Add(name);

			if (globalNames.Count > globalSlots)
				globalSlots = globalNames.Count;

			return index;
		}

		/// <summary>Declare a process-local script event. Returns the local
		/// event index (binding id = hostEventCount + localIndex).</summary>
		public int DeclareEvent(string name)
		{
			int index = declaredEvents.Count;

			declaredEvents.Add(name);

			return index;
		}

		/// <summary>Declare a script-object shape. Returns the shape id.</summary>
		public int DeclareShape(string name, string[] fieldNames, DiligentValue[] defaults)
		{
			int id = declaredShapes.Count;

			declaredShapes.Add(new DiligentShapeInfo(name, fieldNames, defaults));

			return id;
		}

		/// <summary>Record a script function (entry address + arity) for the
		/// SCALL/INVOKE argument-copy ABI.</summary>
		public void AddFunctionInfo(int address, int arity)
		{
			functions.Add(new DiligentFunctionInfo(address, arity));
		}

		/// <summary>Shape info by id (for front-ends resolving member access).</summary>
		public DiligentShapeInfo GetShape(int shapeId) => declaredShapes[shapeId];

		/// <summary>Global slot index for a declared global name.</summary>
		public bool TryGetGlobalSlot(string name, out int slot)
		{
			for (int i = 0; i < globalNames.Count; i++)
			{
				if (globalNames[i] == name)
				{
					slot = i;

					return true;
				}
			}

			slot = -1;

			return false;
		}

		/// <summary>Attach a source position to the NEXT emitted instruction
		/// only (one-shot — clear with <see cref="WithoutSource"/> or emit).</summary>
		public DiligentBytecodeBuilder WithSource(string file, int line, int column)
		{
			pendingSource = (file, line, column);

			return this;
		}

		public DiligentBytecodeBuilder WithoutSource()
		{
			pendingSource = null;

			return this;
		}

		#endregion

		#region Labels

		public DiligentLabel DefineLabel(string nameHint = null)
		{
			int id = nextLabelId++;

			labels.Add(id, nameHint ?? $"L{id}");

			return new DiligentLabel(id);
		}

		public void MarkLabel(DiligentLabel label)
		{
			if (!labels.TryGetValue(label.Id, out string name))
				throw new InvalidOperationException($"UNKNOWN LABEL {label.Id}");

			labelAddresses[name] = code.Count;
		}

		#endregion

		#region Emission

		public DiligentBytecodeBuilder Emit(EDiligentOpcode opcode)
			=> EmitInternal(DiligentInstruction.Make(opcode));

		public DiligentBytecodeBuilder Emit(EDiligentOpcode opcode, DiligentOperand a)
			=> EmitInternal(DiligentInstruction.Make(opcode, a));

		public DiligentBytecodeBuilder Emit(EDiligentOpcode opcode, DiligentOperand a, DiligentOperand b)
			=> EmitInternal(DiligentInstruction.Make(opcode, a, b));

		public DiligentBytecodeBuilder Emit(EDiligentOpcode opcode, DiligentOperand a, DiligentOperand b, DiligentOperand c)
			=> EmitInternal(DiligentInstruction.Make(opcode, a, b, c));

		/// <summary>Emit an instruction whose address operand refers to a label
		/// (e.g. SCALL's function address, LDFUNC).</summary>
		public DiligentBytecodeBuilder EmitLabelTarget(
			EDiligentOpcode opcode,
			DiligentOperand destination,
			DiligentLabel target,
			DiligentOperand argBase)
		{
			if (!labels.TryGetValue(target.Id, out string name))
				throw new InvalidOperationException($"UNKNOWN LABEL {target.Id}");

			labelPatches.Add((code.Count, 1, name));

			return EmitInternal(DiligentInstruction.Make(opcode, destination, DiligentOperand.Address(-1), argBase));
		}

		/// <summary>Emit a jump-family instruction with a label target.</summary>
		public DiligentBytecodeBuilder EmitJump(EDiligentOpcode opcode, DiligentLabel target)
		{
			if (!labels.TryGetValue(target.Id, out string name))
				throw new InvalidOperationException($"UNKNOWN LABEL {target.Id}");

			labelPatches.Add((code.Count, 0, name));

			return EmitInternal(DiligentInstruction.Make(opcode, DiligentOperand.Address(-1)));
		}

		/// <summary>Emit a conditional jump-family instruction with a label target.</summary>
		public DiligentBytecodeBuilder EmitJump(EDiligentOpcode opcode, DiligentLabel target, DiligentOperand conditionSlot)
		{
			if (!labels.TryGetValue(target.Id, out string name))
				throw new InvalidOperationException($"UNKNOWN LABEL {target.Id}");

			labelPatches.Add((code.Count, 0, name));

			return EmitInternal(DiligentInstruction.Make(opcode, DiligentOperand.Address(-1), conditionSlot));
		}

		private DiligentBytecodeBuilder EmitInternal(DiligentInstruction instruction)
		{
			ValidateOperands(instruction);

			TrackSlot(instruction.A);
			TrackSlot(instruction.B);
			TrackSlot(instruction.C);

			if (pendingSource.HasValue)
			{
				debugEntries.Add(new DiligentDebugMap.Entry
				{
					InstructionIndex = code.Count,
					File = pendingSource.Value.file,
					Line = pendingSource.Value.line,
					Column = pendingSource.Value.col
				});

				pendingSource = null; // one-shot
			}

			code.Add(instruction);

			return this;
		}

		private void ValidateOperands(in DiligentInstruction instruction)
		{
			var signature = DiligentOpcodeSignatures.Get(instruction.Op);

			if (signature == null)
				return; // custom-range opcode — handler validates

			CheckOperand(instruction.Op, instruction.A, signature.Value.A, 'A');
			CheckOperand(instruction.Op, instruction.B, signature.Value.B, 'B');
			CheckOperand(instruction.Op, instruction.C, signature.Value.C, 'C');
		}

		private static void CheckOperand(
			EDiligentOpcode opcode,
			in DiligentOperand operand,
			EDiligentOperandKind expected,
			char name)
		{
			// 'None' in the signature means "unused" — anything present is fine
			// (some opcodes take optional operands, e.g. RET's result slot).
			if (expected == EDiligentOperandKind.None)
				return;

			if (operand.Kind != expected)
				throw new InvalidOperationException(
					$"EMIT {opcode}: OPERAND {name} EXPECTED {expected}, GOT {operand.Kind}");
		}

		private void TrackSlot(in DiligentOperand operand)
		{
			if (operand.Kind == EDiligentOperandKind.Slot
				&& operand.Value > maxSlotIndex)
			{
				maxSlotIndex = operand.Value;
			}
		}

		#endregion

		#region Build

		public DiligentProgram Build()
		{
			ResolveLabels();

			var metadata = new DiligentProgramMetadata
			{
				DeclaredEvents = declaredEvents.ToArray(),
				DeclaredShapes = declaredShapes.ToArray(),
				Functions = functions.ToArray()
			};

			return new DiligentProgram(
				name,
				formatVersion,
				code.ToArray(),
				constantPool.ToArray(),
				stringTable.ToArray(),
				maxSlotIndex + 1,
				globalSlots,
				new DiligentDebugMap(debugEntries.ToArray()),
				metadata,
				entryArity: 0,
				globalNames: globalNames.ToArray());
		}

		private void ResolveLabels()
		{
			foreach (var (instructionIndex, operandSlot, label) in labelPatches)
			{
				if (!labelAddresses.TryGetValue(label, out int address))
					throw new InvalidOperationException($"UNRESOLVED LABEL {label}");

				var instruction = code[instructionIndex];

				var target = DiligentOperand.Address(address);

				switch (operandSlot)
				{
					case 0: instruction.A = target; break;
					case 1: instruction.B = target; break;
					case 2: instruction.C = target; break;
				}

				code[instructionIndex] = instruction;
			}
		}

		#endregion
	}

	/// <summary>Opaque label handle produced by <see cref="DiligentBytecodeBuilder"/>.</summary>
	public readonly struct DiligentLabel
	{
		public readonly int Id;

		internal DiligentLabel(int id)
		{
			Id = id;
		}
	}
}
