using System;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// The host's binding registry: functions and events by binding-table id,
	/// variables by name. Built once by the binder, shared read-only by the
	/// host's machines.
	/// </summary>
	public sealed class DiligentBindingTable
	{
		public static readonly DiligentBindingTable Empty = new DiligentBindingTable(
			new DiligentFunctionBinding[0],
			new DiligentEventBinding[0],
			new System.Collections.Generic.Dictionary<string, DiligentVariableBinding>());

		private readonly DiligentFunctionBinding[] functions;

		private readonly DiligentEventBinding[] events;

		private readonly System.Collections.Generic.Dictionary<string, DiligentVariableBinding> variables;

		public DiligentBindingTable(
			DiligentFunctionBinding[] functions,
			DiligentEventBinding[] events,
			System.Collections.Generic.Dictionary<string, DiligentVariableBinding> variables)
		{
			this.functions = functions;

			this.events = events;

			this.variables = variables;
		}

		public int FunctionCount => functions.Length;

		public int EventCount => events.Length;

		public DiligentFunctionBinding GetFunction(int id)
		{
			if (id < 0 || id >= functions.Length)
				throw new ArgumentOutOfRangeException(nameof(id),
					$"FUNCTION BINDING ID {id} OUT OF RANGE (count: {functions.Length})");

			return functions[id];
		}

		public DiligentEventBinding GetEvent(int id)
		{
			if (id < 0 || id >= events.Length)
				throw new ArgumentOutOfRangeException(nameof(id),
					$"EVENT BINDING ID {id} OUT OF RANGE (count: {events.Length})");

			return events[id];
		}

		public bool TryGetVariable(string name, out DiligentVariableBinding binding)
		{
			return variables.TryGetValue(name, out binding);
		}

		public DiligentEventBinding[] Events => events;
	}
}
