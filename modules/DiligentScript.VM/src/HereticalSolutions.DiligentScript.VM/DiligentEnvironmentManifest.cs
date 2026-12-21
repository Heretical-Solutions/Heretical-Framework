using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The compile-time view of the host environment: every symbol a compiler
	/// may reference, with enough type information to check calls statically
	/// (FRONTENDS §1). One registration feeds both this manifest and the
	/// runtime binding table.
	/// </summary>
	public sealed class DiligentEnvironmentManifest
	{
		public readonly struct FunctionEntry
		{
			public FunctionEntry(int id, string name, int arity, bool isAsync, bool mainThreadOnly, Type[] parameterTypes, Type returnType)
			{
				Id = id; Name = name; Arity = arity; IsAsync = isAsync;
				MainThreadOnly = mainThreadOnly; ParameterTypes = parameterTypes; ReturnType = returnType;
			}

			public readonly int Id;
			public readonly string Name;
			public readonly int Arity;
			public readonly bool IsAsync;
			public readonly bool MainThreadOnly;
			public readonly Type[] ParameterTypes;
			public readonly Type ReturnType;
		}

		public readonly struct VariableEntry
		{
			public VariableEntry(string name, Type valueType, bool readOnly)
			{
				Name = name; ValueType = valueType; ReadOnly = readOnly;
			}

			public readonly string Name;
			public readonly Type ValueType;
			public readonly bool ReadOnly;
		}

		public readonly struct EventEntry
		{
			public EventEntry(int id, string name, int arity, Type[] payloadTypes)
			{
				Id = id; Name = name; Arity = arity; PayloadTypes = payloadTypes;
			}

			public readonly int Id;
			public readonly string Name;
			public readonly int Arity;
			public readonly Type[] PayloadTypes;
		}

		private readonly List<FunctionEntry> functions = new List<FunctionEntry>();
		private readonly List<VariableEntry> variables = new List<VariableEntry>();
		private readonly List<EventEntry> events = new List<EventEntry>();

		public IReadOnlyList<FunctionEntry> Functions => functions;
		public IReadOnlyList<VariableEntry> Variables => variables;
		public IReadOnlyList<EventEntry> Events => events;

		public void AddFunction(in FunctionEntry entry) => functions.Add(entry);
		public void AddVariable(in VariableEntry entry) => variables.Add(entry);
		public void AddEvent(in EventEntry entry) => events.Add(entry);

		public bool TryGetFunction(string name, out FunctionEntry entry)
		{
			for (int i = 0; i < functions.Count; i++)
			{
				if (functions[i].Name == name)
				{
					entry = functions[i];

					return true;
				}
			}

			entry = default;

			return false;
		}

		public bool TryGetVariable(string name, out VariableEntry entry)
		{
			for (int i = 0; i < variables.Count; i++)
			{
				if (variables[i].Name == name)
				{
					entry = variables[i];

					return true;
				}
			}

			entry = default;

			return false;
		}

		public bool TryGetEvent(string name, out EventEntry entry)
		{
			for (int i = 0; i < events.Count; i++)
			{
				if (events[i].Name == name)
				{
					entry = events[i];

					return true;
				}
			}

			entry = default;

			return false;
		}
	}
}
